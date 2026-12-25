using UnityEngine;

/*
 * In other scripts’ OnDisable/OnDestroy, don’t use Instance directly:

    void OnDisable()
    {
        if (GameManager.TryGetInstance(out var gm))
            gm.OnSomething -= Handler;
    }
 * 
 */
namespace LgTyLib.Core
{
    public abstract class BaseSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        private static T _instance;
        private static bool _isQuitting;

        /// Safe to call from OnDisable/OnDestroy. Never logs, never creates.
        public static bool HasInstance => !_isQuitting && _instance != null;

        public static bool TryGetInstance(out T instance)
        {
            instance = _isQuitting ? null : _instance;
            return instance != null;
        }

        public static T Instance
        {
            get
            {
                if (_isQuitting) return null; // expected during shutdown, so no warning spam

                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<T>();

                    if (_instance == null)
                        Debug.LogError($"[BaseSingleton] No instance of {typeof(T)} found in the scene.");
#if UNITY_EDITOR
                    else if (FindObjectsByType<T>().Length > 1)
                        Debug.LogError($"[BaseSingleton] Multiple instances of {typeof(T)} detected.");
#endif
                }
                return _instance;
            }
        }

        protected virtual void Awake()
        {
            _isQuitting = false; // fixes stale state when domain reload is disabled

            if (_instance == null)
            {
                _instance = this as T;
            }
            else if (_instance != this)
            {
                Debug.LogError($"[BaseSingleton] Duplicate {typeof(T)} on {gameObject.name}. Destroying.");
                Destroy(gameObject);
            }
        }

        protected virtual void OnApplicationQuit() => _isQuitting = true;

        protected virtual void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}