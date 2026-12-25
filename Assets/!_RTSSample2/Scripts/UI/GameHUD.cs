using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using LgTyLib.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// The whole in-game interface. Panels are rebuilt when the selection changes; while the same thing
/// stays selected only texts and button states are refreshed, so clicks are never lost.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class GameHUD : BaseSingleton<GameHUD>
{
    private const float RefreshInterval = 0.15f;
    private const int MaxToasts = 4;

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private GameplayManager Game => GameplayManager.Instance;
    private PlayerController Player => PlayerController.Instance;
    private TimeSimulationManager Clock => TimeSimulationManager.Instance;

    [Tooltip("Shows the phone layout in the Editor, at the size it has on a real phone.")]
    [SerializeField] private bool previewPhone;

    private UIDocument _document;
    private PanelSettings _panel;
    private bool _compact, _touch;
    private Vector4 _insets;
    private int _fpsFrames;
    private float _fpsSince;
    private Label _fps;
    private Button _speedCycle;

    private VisualElement _root, _safe, _badges, _topBar, _wars, _toasts, _infoPanel, _info, _start, _startStats, _shade, _cardButtons;
    private Label _cardTitle, _cardText, _date, _gold;
    private Button _pause, _speed1, _speed2, _speed4, _speed8, _speed16;

    private readonly List<Action> _infoRefresh = new();
    private readonly List<Action> _warRefresh = new();
    private readonly List<Badge> _badgePool = new();
    private int _badgesUsed, _firstActiveBadge, _firstOwnBadge;
    private Button _quickMove;
    private VisualElement _moveBar;
    private readonly Queue<Action> _cards = new();
    private string _warKey = "";
    private float _nextRefresh;
    private bool _resumeAfterCard;
    private bool _menuOpen;

    /// <summary>True while a card in the middle of the screen waits for an answer.</summary>
    public static bool IsBlocking => _live != null && _live._shade != null && !_live._shade.ClassListContains("hidden");

    private static GameHUD _live;

    /// <summary>Screen position with the origin at the bottom left, as the Input System reports it.</summary>
    public static bool IsPointerOverUI(Vector2 screen)
    {
        if (_live == null || _live._root?.panel == null) return false;
        IPanel panel = _live._root.panel;
        Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
        return panel.Pick(p) != null;
    }

    protected override void Awake()
    {
        base.Awake();
        // A copy, so that the size chosen for this screen is not written into the project.
        _document = GetComponent<UIDocument>();
        _panel = Instantiate(_document.panelSettings);
        _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
        _document.panelSettings = _panel;
    }

    private IEnumerator Start()
    {
        // Every other manager has to finish its own Start first.
        yield return null;
        _live = this;
        _root = _document.rootVisualElement.Q("root");
        _root.parent.pickingMode = PickingMode.Ignore;
        _badges = _root.Q("badges");
        _safe = _root.Q("safe");
        _quickMove = _root.Q<Button>("quickMove");
        _quickMove.clicked += () => Player.SetMarchMode(true);
        _moveBar = _root.Q("moveBar");
        _root.Q<Button>("moveCancel").clicked += () => Player.SetMarchMode(false);
        _fps = _root.Q<Label>("fps");
        _speedCycle = _root.Q<Button>("speedCycle");
        _topBar = _root.Q("topBar");
        _wars = _root.Q("wars");
        _toasts = _root.Q("toasts");
        _infoPanel = _root.Q("info");
        _info = _root.Q<ScrollView>("infoScroll").contentContainer;
        // Only the war boxes themselves block the map, not the empty space of their list.
        var warList = (ScrollView)_wars;
        warList.contentViewport.pickingMode = warList.contentContainer.pickingMode = PickingMode.Ignore;
        warList.Q(className: ScrollView.contentAndVerticalScrollUssClassName).pickingMode = PickingMode.Ignore;
        _root.Q<Button>("closeInfo").clicked += Player.ClearSelection;
        _start = _root.Q("start");
        _startStats = _root.Q("startStats");
        _shade = _root.Q("shade");
        _cardTitle = _root.Q<Label>("cardTitle");
        _cardText = _root.Q<Label>("cardText");
        _cardButtons = _root.Q("cardButtons");
        _date = _root.Q<Label>("date");
        _gold = _root.Q<Label>("gold");
        _pause = _root.Q<Button>("pause");
        _speed1 = _root.Q<Button>("speed1");
        _speed2 = _root.Q<Button>("speed2");
        _speed4 = _root.Q<Button>("speed4");
        _speed8 = _root.Q<Button>("speed8");
        _speed16 = _root.Q<Button>("speed16");

        _pause.clicked += Clock.TogglePause;
        _speed1.clicked += () => Clock.SetTimeScale(1);
        _speed2.clicked += () => Clock.SetTimeScale(2);
        _speed4.clicked += () => Clock.SetTimeScale(4);
        _speed8.clicked += () => Clock.SetTimeScale(8);
        _speed16.clicked += () => Clock.SetTimeScale(16);
        _speedCycle.clicked += () => Clock.SetTimeScale(Clock.IsPaused ? Mathf.Max(1, (int)Clock.TimeScale) : Clock.TimeScale >= (Game.isObserver ? 16 : 4) ? 1 : (int)Clock.TimeScale * 2);
        _root.Q<Button>("menuButton").clicked += OpenMenu;
        _root.Q<Button>("play").clicked += StartSelected;
        _root.Q<Button>("observe").clicked += StartObserving;
        _root.Q<Button>("continue").clicked += LoadGame;

        Player.OnSelectionChanged += RebuildSelection;
        Player.OnHint += Toast;
        Game.OnMessage += Toast;
        Game.OnPeaceOffer += (war, demands) => _cards.Enqueue(() => ShowPeaceOffer(war, demands));
        Game.OnGameOver += (won, text) => _cards.Enqueue(() => ShowGameOver(won, text));

        // The world stands still until a country is picked.
        FitScreen();
        Clock.PauseTime();
        CameraController.Instance.FocusOn(new Vector3(20f, 0f, 30f), 75f);
        Show(_start, true);
        Show(_root.Q("continue"), Game.HasSave);
        RebuildSelection();
    }

    protected override void OnDestroy()
    {
        if (_live == this) _live = null;
        if (_panel) Destroy(_panel);
        base.OnDestroy();
    }

    private void Update()
    {
        if (_live == null) return;
        if (_cards.Count > 0 && !IsBlocking) _cards.Dequeue()();

        Keyboard keys = Keyboard.current;
        if (keys != null && keys.escapeKey.wasPressedThisFrame && Game.hasStarted)
        {
            if (_menuOpen) CloseCard();
            else if (!IsBlocking)
            {
                if (Player.marchMode) Player.SetMarchMode(false);
                else if (Player.selectedArmies.Count > 0 || Player.selectedProvince >= 0) Player.ClearSelection();
                else OpenMenu();
            }
        }

        CountFrames();
        if (Time.unscaledTime < _nextRefresh) return;
        FitScreen();
        _nextRefresh = Time.unscaledTime + RefreshInterval;
        Refresh();
    }

    private void LateUpdate() => PlaceBadges();

    // ── Screen size ────────────────────────────────────────────────

    /// <summary>Makes the whole interface smaller or bigger on phones and tablets.</summary>
    private const float PhoneSize = 0.75f;

    /// <summary>
    /// Sizes the interface. On a computer it follows the window. On a phone or tablet it follows the real
    /// size of the screen, so that buttons fit a finger however many pixels the screen has.
    /// </summary>
    private void FitScreen()
    {
        float w = Screen.width, h = Screen.height;
        bool mobile = UnityEngine.Device.Application.isMobilePlatform || previewPhone;
        float scale;
        if (mobile)
        {
            // Without a real screen to ask, assume a usual phone, or a tablet when the shape is squarer.
            float dpi = previewPhone ? 0f : UnityEngine.Device.Screen.dpi;
            if (dpi <= 0f) dpi = h / (w / h < 1.5f ? 6f : 2.7f);
            scale = Mathf.Clamp(dpi / 160f * 0.85f, h / 860f, h / 460f);
            scale = Mathf.Min(scale, w / 960f); // the top bar needs this much room
            scale *= PhoneSize;
        }
        else scale = Mathf.Sqrt(w / 1920f * (h / 1080f));
        scale = Mathf.Max(0.3f, scale);
        if (!Mathf.Approximately(_panel.scale, scale)) _panel.scale = scale;

        // Keep clear of notches and rounded corners.
        Rect safe = UnityEngine.Device.Screen.safeArea;
        Vector4 insets = mobile ? new Vector4(safe.xMin, h - safe.yMax, w - safe.xMax, safe.yMin) / scale : Vector4.zero;
        insets = Vector4.Max(insets, Vector4.zero);
        if (insets != _insets)
        {
            _insets = insets;
            _safe.style.left = insets.x;
            _safe.style.top = insets.y;
            _safe.style.right = insets.z;
            _safe.style.bottom = insets.w;
        }

        bool compact = mobile || h / scale < 700f || w / scale < 1400f;
        bool touch = InputManager.UsingTouch || previewPhone;
        if (compact == _compact && touch == _touch) return;
        _compact = compact;
        _touch = touch;
        _root.EnableInClassList("compact", compact);
        RebuildSelection();
    }

    private void CountFrames()
    {
        _fpsFrames++;
        float passed = Time.unscaledTime - _fpsSince;
        if (passed < 0.5f) return;
        Show(_fps, GameSettings.ShowFps);
        _fps.text = $"{_fpsFrames / passed:0} FPS";
        _fpsFrames = 0;
        _fpsSince = Time.unscaledTime;
    }

    // ── Start of the game ──────────────────────────────────────────

    private void StartSelected()
    {
        if (!Game.IsLand(Player.selectedProvince)) return;
        Game.StartGame(Game.Owner(Player.selectedProvince));
        BeginPlaying();
        Toast(_touch ? "The world is paused. Tap the play button to begin." : "The world is paused. Press Space or a speed button to begin.");
    }

    private void StartObserving()
    {
        Game.StartObserving();
        BeginPlaying();
        Toast(_touch ? "The world is paused. Tap the play button to begin." : "The world is paused. Press Space or a speed button to begin.");
    }

    private void LoadGame()
    {
        Game.Load();
        if (!Game.hasStarted) { Toast("The saved game could not be loaded."); return; }
        BeginPlaying();
    }

    private void BeginPlaying()
    {
        Show(_start, false);
        Show(_topBar, true);
        _warKey = "";
        _root.EnableInClassList("observer", Game.isObserver);
        Player.ClearSelection();
        Player.FocusCapital();
        Refresh();
    }

    // ── Refreshing ─────────────────────────────────────────────────

    private void Refresh()
    {
        if (!Game.hasStarted) return;
        if (Game.isObserver) RefreshObserver(); else RefreshNation(Game.player);
        RefreshClock();
        foreach (Action a in _infoRefresh) a();
        RefreshWars();
    }

    private void RefreshObserver()
    {
        SetText("nationName", "Observer");
        int alive = 0;
        Nation top = Game.nations[0];
        foreach (Nation n in Game.nations)
        {
            if (n.IsAlive) alive++;
            if (n.development > top.development) top = n;
        }
        SetText("countries", alive.ToString(Culture));
        SetText("warCount", Game.wars.Count.ToString(Culture));
        SetText("largest", $"{top.name}  {Game.WorldShare(top) * 100f:0.0}%");
    }

    private void RefreshNation(Nation me)
    {
        _root.Q("nationSwatch").style.backgroundColor = me.color * 1.4f;
        SetText("nationName", me.name);
        float net = me.income - me.upkeep;
        _gold.text = $"{me.gold:0}  ({Signed(net)}{(_compact ? "" : " / month")})";
        _gold.EnableInClassList("bad", net < 0f || me.gold < 0f);
        SetText("manpower", $"{Number(me.manpower)} / {Number(me.maxManpower)}");
        SetText("army", $"{me.regiments} / {me.forceLimit}");
        SetText("provinces", me.provinceCount.ToString(Culture));
        SetText("goalName", _compact ? $"World (win {Game.worldShareToWin * 100f:0}%)" : $"World share (win at {Game.worldShareToWin * 100f:0}%)");
        SetText("goal", $"{Game.WorldShare(me) * 100f:0.0}%   #{Game.Rank(me)}");
    }

    private void RefreshClock()
    {
        GameDateTime d = Clock.CurrentDate;
        _date.text = new DateTime(Mathf.Max(1, d.year), d.month, d.day).ToString("d MMM yyyy", Culture);
        _pause.text = Clock.IsPaused ? "\u25B6" : "II";
        _pause.EnableInClassList("on", Clock.IsPaused);
        _speed1.EnableInClassList("on", !Clock.IsPaused && Clock.TimeScale == 1);
        _speed2.EnableInClassList("on", !Clock.IsPaused && Clock.TimeScale == 2);
        _speed4.EnableInClassList("on", !Clock.IsPaused && Clock.TimeScale == 4);
        _speed8.EnableInClassList("on", !Clock.IsPaused && Clock.TimeScale == 8);
        _speed16.EnableInClassList("on", !Clock.IsPaused && Clock.TimeScale == 16);

        _speedCycle.text = $"{Mathf.Max(1, (int)Clock.TimeScale)}x";
        _speedCycle.EnableInClassList("on", !Clock.IsPaused);
    }

    // ── Selection panel ────────────────────────────────────────────

    private void RebuildSelection()
    {
        _info.Clear();
        _infoRefresh.Clear();

        if (!Game.hasStarted)
        {
            RebuildStart();
            Show(_infoPanel, false);
            return;
        }

        bool army = Player.selectedArmies.Count > 0;
        Show(_moveBar, Player.marchMode && army);
        SetText("moveText", _touch ? "Tap a province to move or attack" : "Click a province to move or attack");
        bool province = Game.IsLand(Player.selectedProvince);
        Show(_infoPanel, army || province);
        if (army) BuildArmy();
        else if (province) BuildProvince(Player.selectedProvince);
        foreach (Action a in _infoRefresh) a();
    }

    private void RebuildStart()
    {
        bool picked = Game.IsLand(Player.selectedProvince);
        _root.Q<Button>("play").SetEnabled(picked);
        _startStats.Clear();
        SetText("startHint", picked ? "" : $"{(_touch ? "Tap" : "Click")} any country on the map. Hold {Game.worldShareToWin * 100f:0}% of the world's development to win.");
        Show(_root.Q("startHint"), !picked);
        if (!picked) return;
        Nation n = Game.NationAt(Player.selectedProvince);
        VisualElement head = Header(n, n.name);
        head.style.marginTop = 14;
        _startStats.Add(head);
        Pair(_startStats, "World rank", $"#{Game.Rank(n)}");
        Pair(_startStats, "Provinces", n.provinceCount.ToString(Culture));
        Pair(_startStats, "World share", $"{Game.WorldShare(n) * 100f:0.0}%");
        Pair(_startStats, "Income", $"{n.income:0.0} gold / month");
    }

    private void BuildProvince(int p)
    {
        Nation me = Game.player;
        // The owner can change while the panel is open, for example at a peace deal.
        int owner = Game.Owner(p);
        _infoRefresh.Add(() => { if (Game.Owner(p) != owner) _root.schedule.Execute(RebuildSelection); });

        Nation n = Game.NationAt(p);
        _info.Add(Header(n, n.name, n.capital == p ? $"Capital province {p}" : $"Province {p}"));
        Label dev = Pair(_info, "Development"), pop = Pair(_info, "Population"), held = Pair(_info, "Held by");
        _infoRefresh.Add(() =>
        {
            dev.text = Game.Development(p).ToString("0.0", Culture);
            pop.text = Number(Game.Population(p) * 1000f);
            Nation holder = Game.nations[Game.Controller(p)];
            held.text = holder.name;
            Show(held.parent, holder != Game.NationAt(p));
        });

        if (n == me)
        {
            Label queue = Pair(_info, "In training");
            _infoRefresh.Add(() => { int q = Game.RecruitsIn(p); queue.text = $"{q * GameplayManager.RegimentSize:N0} men"; Show(queue.parent, q > 0); });
            Command($"Recruit 1,000 men   {GameplayManager.RegimentCost:0} gold", () => Game.Recruit(me, p), () => Game.WhyNotRecruit(me, p), "primary");
            Button develop = Command("", () => Game.Develop(me, p), () => Game.WhyNotDevelop(me, p));
            _infoRefresh.Add(() => develop.text = $"Develop   {Game.DevelopCost(p):0} gold");
            return;
        }

        Line(_info);
        Label rank = Pair(_info, "World rank"), size = Pair(_info, "Provinces"), soldiers = Pair(_info, "Soldiers");
        if (me == null)
        {
            Label foes = Pair(_info, "At war with");
            foes.AddToClassList("wrap");
            _infoRefresh.Add(() =>
            {
                rank.text = $"#{Game.Rank(n)}";
                size.text = n.provinceCount.ToString(Culture);
                soldiers.text = Number(n.soldiers);
                int count = 0, enemy = -1;
                foreach (War w in Game.wars) if (w.Involves(n.index)) { count++; enemy = w.Enemy(n.index); }
                foes.text = count == 0 ? "Nobody" : count == 1 ? Game.nations[enemy].name : $"{count} countries";
            });
            return;
        }
        Label mine = Pair(_info, "Your soldiers");
        _infoRefresh.Add(() =>
        {
            rank.text = $"#{Game.Rank(n)}";
            size.text = n.provinceCount.ToString(Culture);
            soldiers.text = Number(n.soldiers);
            mine.text = Number(me.soldiers);
            soldiers.EnableInClassList("bad", n.soldiers > me.soldiers);
        });
        if (Game.AtWar(me.index, n.index))
        {
            var note = new Label("You are at war.") { name = "atWar" };
            note.AddToClassList("bad");
            note.style.marginTop = 10;
            _info.Add(note);
            return;
        }
        Command("Declare war", () => ConfirmWar(n), () => Game.WhyNotDeclareWar(me.index, n.index), "war");
    }

    private void BuildArmy()
    {
        List<Army> armies = Player.selectedArmies;
        Army first = armies[0];
        Nation n = Game.nations[first.nation];
        _info.Add(Header(n, armies.Count > 1 ? $"{armies.Count} armies" : "Army", n.name));
        Label men = Pair(_info, "Men"), morale = Pair(_info, "Morale"), state = Pair(_info, "Status");
        _infoRefresh.Add(() =>
        {
            if (armies.Count == 0) return;
            float sum = 0f, max = 0f, mor = 0f;
            foreach (Army a in armies) { sum += a.men; max += a.maxMen; mor += a.morale * a.men; }
            men.text = $"{sum:N0} / {max:N0}";
            morale.text = $"{mor / Mathf.Max(1f, sum) * 100f:0}%";
            state.text = StatusOf(armies[0]);
        });
        if (first.nation != Game.playerIndex) return;

        Button march = Command("", () => Player.SetMarchMode(!Player.marchMode), null, "primary");
        march.text = Player.marchMode ? "Cancel" : "Move/Attack";
        if (!Player.marchMode) _info.Add(Reason(_touch ? "Or hold a finger on a province." : "Or right-click a province. Shift-click adds armies."));

        var modes = new VisualElement();
        modes.AddToClassList("row");
        _info.Add(modes);
        if (_touch)
        {
            Button group = Command("", () => Player.SetGroupMode(!Player.groupMode), null, null, modes);
            group.text = Player.groupMode ? "Tap armies" : "Add armies";
            group.EnableInClassList("on", Player.groupMode);
        }

        Button auto = Command("", () => { bool on = !first.autoAdvance; foreach (Army a in armies) a.autoAdvance = on; }, null, null, modes);
        _infoRefresh.Add(() => auto.text = (_touch ? "Auto: " : "Automatic orders: ") + (first.autoAdvance ? "on" : "off"));

        if (!_compact) _info.Add(Reason("When on, waiting armies defend your land and keep occupying the enemy land they stand on."));

        var row = new VisualElement();
        row.AddToClassList("row");
        _info.Add(row);
        if (armies.Count == 1)
        {
            Command("Split", () => { Army b = Game.Split(first); if (b != null) Player.SelectArmy(b, true); },
                () => first.men < 2f * GameplayManager.RegimentSize || first.fighting ? "" : null, null, row);
            Command("Merge", () => { Game.Merge(first); RebuildSelection(); }, () => Game.CanMerge(first) ? null : "", null, row);
        }
        Command("Disband", () => Ask("Disband the selected soldiers?", "The men go home and return to your manpower.",
            ("Disband", "war", () => { foreach (Army a in armies.ToArray()) if (!a.fighting) Game.Disband(a); Player.ClearSelection(); }),
            ("Keep them", null, null)), () => armies.TrueForAll(a => a.fighting) ? "" : null, null, row);
        ShareWidth(modes);
        ShareWidth(row);
    }

    private static void ShareWidth(VisualElement row)
    {
        foreach (VisualElement b in row.Children()) { b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.paddingLeft = b.style.paddingRight = 4; }
        for (int i = 1; i < row.childCount; i++) row[i].style.marginLeft = 8;
    }

    private string StatusOf(Army a)
    {
        if (a.fighting) return a.battleBonus > 0f ? $"In battle, +{a.battleBonus * 100f:0}% damage" : "In battle";
        if (a.retreating) return "Retreating";
        if (a.IsMoving) return $"Moving, {Mathf.CeilToInt(Game.DaysToArrive(a))} days left";
        if (a.siege > 0f) return $"Occupying, {a.siege * 100f:0}%";
        return "Waiting";
    }

    // ── Wars ───────────────────────────────────────────────────────

    private void RefreshWars()
    {
        string key = "";
        foreach (War w in Game.wars) if (w.Involves(Game.playerIndex)) key += w.attacker + ">" + w.defender + ";";
        if (key != _warKey)
        {
            _warKey = key;
            _wars.Clear();
            _warRefresh.Clear();
            foreach (War w in Game.wars) if (w.Involves(Game.playerIndex)) BuildWar(w);
            // The province panel offers different actions in war and peace.
            RebuildSelection();
        }
        foreach (Action a in _warRefresh) a();
    }

    private void BuildWar(War w)
    {
        int me = Game.playerIndex;
        Nation enemy = Game.nations[w.Enemy(me)];
        var box = new VisualElement();
        box.AddToClassList("war-row");
        _wars.Add(box);

        var title = new Label("War with " + enemy.name);
        title.AddToClassList("wrap");
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        box.Add(title);
        Label score = Pair(box, "War score"), foe = Pair(box, "Enemy soldiers");
        var bar = new VisualElement(); bar.AddToClassList("bar");
        var fill = new VisualElement(); fill.AddToClassList("bar-fill");
        bar.Add(fill); box.Add(bar);

        var peace = new Button(() => OpenPeace(w)) { text = "Make peace" };
        peace.AddToClassList("btn");
        box.Add(peace);

        _warRefresh.Add(() =>
        {
            float s = Mathf.Round(w.ScoreFor(me));
            score.text = Signed(s, "0");
            score.EnableInClassList("good", s > 0f);
            score.EnableInClassList("bad", s < 0f);
            foe.text = Number(enemy.soldiers);
            fill.style.width = Length.Percent((s + 100f) * 0.5f);
        });
    }

    private void OpenPeace(War w)
    {
        int me = Game.playerIndex, enemy = w.Enemy(me);
        string foe = Game.nations[enemy].name;
        int taken = Game.OccupiedCount(me, enemy), lost = Game.OccupiedCount(enemy, me);
        string noDemand = Game.WhyNotDemand(w), noWhite = Game.WhyNotWhitePeace(w);
        string text = $"You hold {taken} of their provinces. They hold {lost} of yours.";
        if (noDemand != null) text += "\nDemand land: " + noDemand;
        if (noWhite != null) text += "\nWhite peace: " + noWhite;

        var options = new List<(string, string, Action)>();
        if (noDemand == null) options.Add(($"Take the {taken} provinces you hold", "primary", () => Settle(w, me)));
        if (noWhite == null) options.Add(("White peace, nobody gains land", null, () => Settle(w, -1)));
        options.Add((lost > 0 ? $"Give up the {lost} provinces they hold" : "Admit defeat", null, () => Settle(w, enemy)));
        options.Add(("Keep fighting", null, null));
        Ask("Peace with " + foe, text, options.ToArray());
    }

    /// <summary>The war may have ended by itself while a card was open.</summary>
    private void Settle(War w, int winner)
    {
        if (Game.wars.Contains(w)) Game.MakePeace(w, winner);
    }

    private void ConfirmWar(Nation n)
    {
        Nation me = Game.player;
        Ask($"Declare war on {n.name}?",
            $"They have {Number(n.soldiers)} soldiers, you have {Number(me.soldiers)}. Occupy their provinces, then make peace to keep the land.",
            ("Declare war", "war", () => Game.DeclareWar(me.index, n.index)),
            ("Not now", null, null));
    }

    private void ShowPeaceOffer(War w, bool demands)
    {
        if (!Game.wars.Contains(w)) return;
        int me = Game.playerIndex, enemy = w.Enemy(me);
        int lost = Game.OccupiedCount(enemy, me);
        string foe = Game.nations[enemy].name;
        Ask($"{foe} offers peace",
            demands ? $"They want to keep the {lost} provinces they hold." : "They ask for a white peace. Nobody gains land.",
            ("Accept", "primary", () => Settle(w, demands ? enemy : -1)),
            ("Refuse", null, null));
    }

    private void ShowGameOver(bool won, string text)
    {
        var options = new List<(string, string, Action)>();
        options.Add(("New game", "primary", Restart));
        // A defeated country has nothing left to play with.
        if (Game.player.IsAlive) options.Add(("Keep playing", null, Game.KeepPlaying));
        options.Add(("Quit", null, Quit));
        Ask(won ? "Victory" : "Defeat", text, options.ToArray());
    }

    // ── Menu and cards ─────────────────────────────────────────────

    private void OpenMenu()
    {
        if (IsBlocking) return;
        var options = new List<(string, string, Action)>
        {
            ("Resume", "primary", null),
        };
        if (!Game.isObserver) options.Add(("Save game", null, Game.Save));
        if (Game.HasSave) options.Add(("Load game", null, LoadGame));
        options.Add(("New game", null, Restart));
        options.Add(("Quit", null, Quit));
        Ask("Menu", _touch
            ? "Drag: move the map   Pinch: zoom   Tap: select\nHold a finger on a province: move the selected army there"
            : $"Space: pause   {(Game.isObserver ? "1 to 5: speed" : "1, 2, 3: speed   Home: capital")}\nWheel or Q, E: zoom   Drag, WASD or arrows: move the map", options.ToArray());
        AddSettings();
        _menuOpen = true;
    }

    /// <summary>Switches at the bottom of the menu. They change at once and leave the menu open.</summary>
    private void AddSettings()
    {
        var row = new VisualElement();
        row.AddToClassList("row");
        _cardButtons.Add(row);
        Button Switch(Func<string> label, Action change)
        {
            var b = new Button { text = label() };
            b.clicked += () => { change(); b.text = label(); };
            b.AddToClassList("btn");
            b.AddToClassList("stack");
            row.Add(b);
            return b;
        }
        Switch(() => GameSettings.ShowFps ? "FPS counter: on" : "FPS counter: off",
            () => { GameSettings.ShowFps = !GameSettings.ShowFps; Show(_fps, GameSettings.ShowFps); });
        Switch(() => GameSettings.FrameLimit > 0 ? $"Frame rate: {GameSettings.FrameLimit}" : "Frame rate: max", GameSettings.NextFrameLimit);
    }

    private void Ask(string title, string text, params (string label, string style, Action act)[] options)
    {
        if (!IsBlocking) _resumeAfterCard = !Clock.IsPaused;
        Clock.PauseTime();
        _cardTitle.text = title;
        _cardText.text = text;
        _cardButtons.Clear();
        foreach ((string label, string style, Action act) in options)
        {
            var b = new Button(() => { CloseCard(); act?.Invoke(); }) { text = label };
            b.AddToClassList("btn");
            b.AddToClassList("stack");
            if (style != null) b.AddToClassList(style);
            _cardButtons.Add(b);
        }
        Show(_shade, true);
    }

    private void CloseCard()
    {
        _menuOpen = false;
        Show(_shade, false);
        if (_resumeAfterCard) Clock.ResumeTime();
    }

    private static void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Toast(string text)
    {
        // Clicking the same thing again renews the message instead of stacking copies.
        for (int i = _toasts.childCount - 1; i >= 0; i--)
            if (_toasts[i] is Label old && old.text == text) old.RemoveFromHierarchy();
        var t = new Label(text) { pickingMode = PickingMode.Ignore };
        t.AddToClassList("toast");
        _toasts.Add(t);
        while (_toasts.childCount > MaxToasts) _toasts.RemoveAt(0);
        t.schedule.Execute(t.RemoveFromHierarchy).StartingIn(5000);
    }

    // ── Army badges ────────────────────────────────────────────────

    private sealed class Badge
    {
        public VisualElement box, flag;
        public Label count;
        public Army army;
        public Vector2 at; // top centre, in panel units
        public float Width => float.IsNaN(box.layout.width) || box.layout.width < 1f ? 84f : box.layout.width;
    }

    private const float BadgeHeight = 36f;

    /// <summary>
    /// The player's or an enemy's army whose label is under the pointer. With a margin the label is a bit
    /// easier to hit than it looks.
    /// </summary>
    public static Army ArmyAt(Vector2 screen, bool margin)
    {
        if (_live == null || _live._root?.panel == null) return null;
        Vector2 p = RuntimePanelUtils.ScreenToPanel(_live._root.panel, new Vector2(screen.x, Screen.height - screen.y));
        // The label itself comes first, so that the margin of a neighbour never takes its clicks.
        // On a touch screen the margin makes up for the smaller labels: a finger needs the same room as ever.
        Army hit = _live.LabelAt(p, 0f);
        return hit != null || !margin ? hit : _live.LabelAt(p, _live._touch ? 19f : 4f);
    }

    private Army LabelAt(Vector2 p, float extra)
    {
        // Later labels are drawn on top of earlier ones.
        for (int i = _badgesUsed - 1; i >= _firstActiveBadge; i--)
        {
            Badge b = _badgePool[i];
            if (Mathf.Abs(p.x - b.at.x) <= b.Width * 0.5f + extra && p.y >= b.at.y - extra && p.y <= b.at.y + BadgeHeight + extra)
                return b.army;
        }
        return null;
    }

    private void PlaceBadges()
    {
        if (_root?.panel == null) return;
        List<ArmyRenderer.View> views = ArmyRenderer.Instance.visible;
        _badgesUsed = 0;
        int me = Game.playerIndex;
        // Countries at peace first, then enemies, then the player's own, so that those end up on top.
        foreach (ArmyRenderer.View v in views)
            if (v.army.nation != me && !Game.IsActiveForeign(v.army.nation)) PlaceBadge(v, false, false);
        _firstActiveBadge = _badgesUsed;
        foreach (ArmyRenderer.View v in views)
            if (v.army.nation != me && Game.IsActiveForeign(v.army.nation)) PlaceBadge(v, false, true);
        _firstOwnBadge = _badgesUsed;
        foreach (ArmyRenderer.View v in views)
            if (v.army.nation == me) PlaceBadge(v, true, false);
        for (int i = _badgesUsed; i < _badgePool.Count; i++) _badgePool[i].box.style.display = DisplayStyle.None;
        PlaceQuickMove();
    }

    private void PlaceBadge(ArmyRenderer.View v, bool mine, bool enemy)
    {
        if (_badgesUsed == _badgePool.Count)
        {
            var made = new Badge
            {
                box = new VisualElement { pickingMode = PickingMode.Ignore },
                flag = new VisualElement { pickingMode = PickingMode.Ignore },
                count = new Label { pickingMode = PickingMode.Ignore }
            };
            made.box.AddToClassList("badge");
            made.flag.AddToClassList("flag");
            made.box.style.translate = new Translate(Length.Percent(-50), 0);
            made.box.Add(made.flag);
            made.box.Add(made.count);
            _badges.Add(made.box);
            _badgePool.Add(made);
        }
        Badge b = _badgePool[_badgesUsed];
        b.army = v.army;
        string men = Number(v.army.men);
        if (b.count.text != men) b.count.text = men;

        Vector3 s = CameraController.Instance.mainCamera.WorldToScreenPoint(v.position);
        b.at = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(s.x, Screen.height - s.y)) + new Vector2(0f, 5f);
        // The player's own labels never cover each other, or one of them could not be clicked.
        if (mine)
            for (int tries = 0; tries < 8; tries++)
            {
                Badge covered = null;
                for (int i = _firstOwnBadge; i < _badgesUsed && covered == null; i++)
                {
                    Badge other = _badgePool[i];
                    if (Mathf.Abs(other.at.x - b.at.x) < (other.Width + b.Width) * 0.5f && Mathf.Abs(other.at.y - b.at.y) < BadgeHeight) covered = other;
                }
                if (covered == null) break;
                b.at.y = covered.at.y + BadgeHeight + 2f;
            }

        b.box.style.display = DisplayStyle.Flex;
        b.box.style.left = b.at.x;
        b.box.style.top = b.at.y;
        b.flag.style.backgroundColor = Game.nations[v.army.nation].color * 1.4f;
        b.box.EnableInClassList("mine", mine);
        b.box.EnableInClassList("enemy", enemy);
        b.box.EnableInClassList("selected", Player.selectedArmies.Contains(v.army));
        _badgesUsed++;
    }

    /// <summary>The "Move/Attack" button beside the label of the selected army.</summary>
    private void PlaceQuickMove()
    {
        Badge at = null;
        if (Player.CanOrder && !Player.marchMode && !Player.groupMode && !Player.selectedArmies.TrueForAll(a => a.fighting || a.retreating))
            for (int i = _firstOwnBadge; i < _badgesUsed && at == null; i++)
                if (_badgePool[i].army == Player.selectedArmies[0]) at = _badgePool[i];
        Show(_quickMove, at != null);
        if (at == null) return;
        _quickMove.style.left = at.at.x + at.Width * 0.5f + 6f;
        _quickMove.style.top = at.at.y + BadgeHeight * 0.5f - (_compact ? 25f : 22f);
    }

    // ── Small building blocks ──────────────────────────────────────

    private static VisualElement Header(Nation n, string title, string sub = null)
    {
        var row = new VisualElement();
        row.AddToClassList("row");
        row.style.marginBottom = 8;
        var swatch = new VisualElement();
        swatch.AddToClassList("swatch");
        swatch.style.backgroundColor = n.color * 1.4f;
        row.Add(swatch);
        var texts = new VisualElement();
        texts.style.flexShrink = 1;
        var t = new Label(title); t.AddToClassList("title"); texts.Add(t);
        if (sub != null) { var s = new Label(sub); s.AddToClassList("muted"); s.AddToClassList("small"); texts.Add(s); }
        row.Add(texts);
        return row;
    }

    private static Label Pair(VisualElement parent, string name, string value = "")
    {
        var row = new VisualElement();
        row.AddToClassList("pair");
        var l = new Label(name); l.AddToClassList("muted");
        var v = new Label(value);
        row.Add(l); row.Add(v);
        parent.Add(row);
        return v;
    }

    private static void Line(VisualElement parent)
    {
        var l = new VisualElement(); l.AddToClassList("line"); parent.Add(l);
    }

    private static Label Reason(string text) { var l = new Label(text); l.AddToClassList("reason"); return l; }

    /// <summary>A button that greys out and explains itself while whyNot returns a reason.</summary>
    private Button Command(string text, Action act, Func<string> whyNot, string style = null, VisualElement parent = null)
    {
        var b = new Button { text = text };
        b.clicked += () => { act(); foreach (Action a in _infoRefresh.ToArray()) a(); };
        b.AddToClassList("btn");
        b.AddToClassList("stack");
        if (style != null) b.AddToClassList(style);
        (parent ?? _info).Add(b);
        if (whyNot == null) return b;
        Label reason = null;
        if (parent == null) { reason = Reason(""); _info.Add(reason); }
        _infoRefresh.Add(() =>
        {
            string why = whyNot();
            b.SetEnabled(why == null);
            if (reason == null) return;
            reason.text = why ?? "";
            Show(reason, !string.IsNullOrEmpty(why));
        });
        return b;
    }

    private void SetText(string element, string text)
    {
        Label l = _root.Q<Label>(element);
        if (l.text != text) l.text = text;
    }

    private static void Show(VisualElement e, bool on) => e.EnableInClassList("hidden", !on);

    private static string Signed(float v, string format = "0.0") => (v >= 0f ? "+" : "") + v.ToString(format, Culture);

    private static string Number(float v) =>
        v >= 999500f ? (v / 1e6f).ToString("0.0", Culture) + "M" :
        v >= 1000f ? (v / 1000f).ToString("0.0", Culture) + "k" : v.ToString("0", Culture);
}
