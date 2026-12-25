// GameData.Game.cs  ← YOUR file, edit freely
namespace LgTyLib.Modules.DataPersistence
{
    // ╔══════════════════════════════════════════════════════╗
    // ║  GAME FILE — EDIT THIS ONE                          ║
    // ║  Add / remove fields here for each new project      ║
    // ╚══════════════════════════════════════════════════════╝
    public partial class GameData
    {
        // --- Game-specific fields ---
        // Add your fields here, e.g:
        // public int level;
        // public bool bossDefeated;
        public float score;
        public int timeScale;
        public GameDateTime currentDate;

        // Everything GameplayManager needs to rebuild a running game.
        public int player;
        public int today;
        public bool endless;
        public int nextArmyId;
        public int[] owners;
        public int[] controllers;
        public float[] development;
        public float[] population;
        public System.Collections.Generic.List<Nation> nations;
        public System.Collections.Generic.List<Army> armies;
        public System.Collections.Generic.List<War> wars;
        public System.Collections.Generic.List<Truce> truces;
        public System.Collections.Generic.List<RecruitOrder> recruits;

    }
}