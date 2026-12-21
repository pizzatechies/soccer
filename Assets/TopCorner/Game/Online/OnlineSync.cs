using System;
using System.Threading.Tasks;
using TopCorner.Core;
using TopCorner.Core.Online;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// Keeps the save in the cloud and the best run on the leaderboard, whenever there is a connection.
    /// Everything is optional: with no connection, no linked project or the switch off, the game simply
    /// plays offline, and the next time it is online it catches up.
    /// </summary>
    public sealed class OnlineSync : MonoBehaviour
    {
        const float UploadDelay = 4f;
        const float RetryEvery = 60f;

        GameDirector _d;
        bool _starting;
        bool _dirty;
        bool _uploading;
        float _uploadAt;
        float _retryAt;
        int _submittedBest = -1;

        public IOnlineBackend Backend { get; private set; }
        public string Status { get; private set; } = "";
        public event Action Changed;

        public bool Online => Backend.SignedIn;

        public static OnlineSync Attach(GameDirector d)
        {
            OnlineSync s = d.gameObject.AddComponent<OnlineSync>();
            s._d = d;
#if TOPCORNER_ONLINE
            s.Backend = new UgsBackend();
#else
            s.Backend = new OfflineBackend();
#endif
            s.Status = s.Backend.Available ? "Offline" : "Online features are off in this build.";
            d.Online = s;
            SaveStore.Saved += s.OnSaved;
            return s;
        }

        void OnDestroy() => SaveStore.Saved -= OnSaved;

        void Start() => _ = Connect();

        void OnSaved(SaveData d)
        {
            _dirty = true;
            _uploadAt = Time.unscaledTime + UploadDelay;
        }

        void Update()
        {
            if (!Backend.Available) return;
            if (!Backend.SignedIn)
            {
                if (!_starting && Time.unscaledTime >= _retryAt) _ = Connect();
                return;
            }
            if (_dirty && !_uploading && Time.unscaledTime >= _uploadAt) _ = Upload();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && _dirty && Backend.SignedIn && !_uploading) _ = Upload();
        }

        /// <summary>Signs in, then brings down the cloud save if it should win, then pushes ours.</summary>
        public async Task Connect()
        {
            if (!Backend.Available || _starting) return;
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                SetStatus("Offline");
                _retryAt = Time.unscaledTime + RetryEvery;
                return;
            }
            _starting = true;
            try
            {
                await Backend.SignInAsync();
                await Merge();
                SetStatus("Online as " + Backend.PlayerName);
            }
            catch (Exception e)
            {
                Debug.Log("Top Corner: playing offline. " + e.Message);
                SetStatus("Offline");
                _retryAt = Time.unscaledTime + RetryEvery;
            }
            finally
            {
                _starting = false;
            }
        }

        async Task Merge()
        {
            string json = await Backend.LoadSaveAsync();
            SaveData cloud = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { cloud = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception) { cloud = null; }
            }
            if (cloud != null && SaveSync.Pick(_d.Save, cloud) == SaveSync.Choice.TakeCloud && CanReplaceSave())
            {
                _d.AdoptSave(SaveSync.Adopt(_d.Save, cloud));
                _dirty = false;
            }
            else
            {
                _dirty = true;
                _uploadAt = 0f;
            }
            await SubmitBest();
        }

        /// <summary>The save is only swapped while nothing is being played.</summary>
        bool CanReplaceSave() => _d.State == GameState.Title || _d.State == GameState.Ranks;

        async Task Upload()
        {
            _uploading = true;
            _dirty = false;
            try
            {
                await Backend.SaveAsync(JsonUtility.ToJson(_d.Save));
                await SubmitBest();
            }
            catch (Exception e)
            {
                Debug.Log("Top Corner: cloud save will retry. " + e.Message);
                _dirty = true;
                _uploadAt = Time.unscaledTime + RetryEvery;
            }
            finally
            {
                _uploading = false;
            }
        }

        async Task SubmitBest()
        {
            int best = _d.Save.best;
            if (best <= 0 || best == _submittedBest) return;
            await Backend.SubmitBestAsync(best);
            _submittedBest = best;
        }

        /// <summary>Links a Unity account so the save follows the player to other devices.</summary>
        public async Task LinkAccount()
        {
            if (!Backend.Available) return;
            try
            {
                SetStatus("Signing in...");
                await Backend.LinkAccountAsync();
                await Merge();
                SetStatus("Account linked. Online as " + Backend.PlayerName);
            }
            catch (Exception e)
            {
                Debug.Log("Top Corner: account link failed. " + e.Message);
                SetStatus("Sign-in didn't finish. Try again later.");
            }
        }

        void SetStatus(string s)
        {
            Status = s;
            Changed?.Invoke();
        }
    }
}
