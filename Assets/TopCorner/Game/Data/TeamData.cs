using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TopCorner.Core.Data;
using TopCorner.Core.Match;
using UnityEngine;
using UnityEngine.Networking;

namespace TopCorner.Game
{
    /// <summary>
    /// Team files on this device: the last one downloaded or pasted, and your own edits on top of it.
    /// Both are kept in the app's data folder, so the game plays the same with or without a connection.
    /// With a web address set, the file is checked again at most once a day, only when online.
    /// </summary>
    public sealed class TeamData : MonoBehaviour
    {
        public const string DownloadFile = "teams_download.json";
        public const string EditsFile = "teams_edits.json";
        public const int MaxBytes = 1 << 20;
        public const int TimeoutSeconds = 15;
        static readonly TimeSpan CheckEvery = TimeSpan.FromDays(1);

        static TeamPack _downloaded;
        static TeamPack _edits = new TeamPack();

        GameDirector _d;
        Coroutine _fetch;

        public bool Busy => _fetch != null;
        public string Status { get; private set; } = "";
        public bool StatusIsError { get; private set; }

        /// <summary>Raised when the teams or the status line change.</summary>
        public event Action Changed;

        public static bool HasDownload => _downloaded != null;

        // ------------------------------------------------------------------ start up

        /// <summary>Reads both files and applies them. Runs before the save loads, so new squads get the right names.</summary>
        public static void LoadCached()
        {
            _downloaded = Read(DownloadFile);
            _edits = Read(EditsFile) ?? new TeamPack();
            Apply();
        }

        public static TeamData Attach(GameDirector d)
        {
            TeamData t = d.gameObject.AddComponent<TeamData>();
            t._d = d;
            t.Status = HasDownload ? "Using the saved team file." : "Using the built-in teams.";
            d.Teams = t;
            return t;
        }

        void Start()
        {
            string url = _d.Save.teamDataUrl;
            if (string.IsNullOrEmpty(url) || Application.internetReachability == NetworkReachability.NotReachable) return;
            var last = new DateTime(Math.Max(0L, Math.Min(_d.Save.teamDataChecked, DateTime.MaxValue.Ticks)), DateTimeKind.Utc);
            if (DateTime.UtcNow - last < CheckEvery) return;
            Download(url, quiet: true);
        }

        static void Apply() => TeamPacks.Apply(_downloaded, _edits);

        // ------------------------------------------------------------------ files

        static string PathOf(string file) => Path.Combine(Application.persistentDataPath, file);

        static TeamPack Read(string file)
        {
            try
            {
                string path = PathOf(file);
                if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes) return null;
                return Parse(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Top Corner: could not read " + file + ". " + e.Message);
                return null;
            }
        }

        static void Write(string file, TeamPack pack)
        {
            try
            {
                string path = PathOf(file);
                if (pack == null)
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(pack, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Top Corner: could not write " + file + ". " + e.Message);
            }
        }

        /// <summary>A cleaned team file from JSON text, or null when it isn't one.</summary>
        public static TeamPack Parse(string json, List<string> problems = null)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaxBytes) return null;
            try
            {
                TeamPack raw = JsonUtility.FromJson<TeamPack>(json);
                return raw == null ? null : TeamPacks.Clean(raw, problems);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ downloads and the clipboard

        /// <summary>Checks a web address: https only, so it works on phones and can't be read on the way.</summary>
        public static bool ValidUrl(string url)
        {
            return Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri u) && u.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(u.Host);
        }

        public void Download(string url, bool quiet = false)
        {
            url = url?.Trim() ?? "";
            if (!ValidUrl(url))
            {
                SetStatus("The address must start with https://", true);
                return;
            }
            if (Busy) return;
            _d.Save.teamDataUrl = url;
            SaveStore.Save(_d.Save);
            if (!quiet) SetStatus("Downloading...", false);
            _fetch = StartCoroutine(Fetch(url, quiet));
        }

        IEnumerator Fetch(string url, bool quiet)
        {
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = TimeoutSeconds;
                UnityWebRequestAsyncOperation op = req.SendWebRequest();
                bool tooBig = false;
                while (!op.isDone)
                {
                    if (req.downloadedBytes > MaxBytes)
                    {
                        tooBig = true;
                        req.Abort();
                        break;
                    }
                    yield return null;
                }
                _fetch = null;

                if (tooBig || (req.downloadHandler?.data?.Length ?? 0) > MaxBytes)
                {
                    SetStatus("That file is too big (over 1 MB).", true, quiet);
                    yield break;
                }
                if (req.result != UnityWebRequest.Result.Success)
                {
                    string why = req.result == UnityWebRequest.Result.ConnectionError ? "No connection." : "The file could not be downloaded (" + req.responseCode + ").";
                    SetStatus(why + " " + (HasDownload ? "Using the saved team file." : "Using the built-in teams."), true, quiet);
                    yield break;
                }
                Take(req.downloadHandler.text, "Downloaded", quiet);
            }
        }

        /// <summary>Uses a team file copied to the clipboard, so a file can be loaded with no web address at all.</summary>
        public void Paste()
        {
            Take(GUIUtility.systemCopyBuffer, "Pasted", false);
        }

        /// <summary>Copies the teams as they are now to the clipboard, as a team file.</summary>
        public void Copy()
        {
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(TeamPacks.Export(), true);
            SetStatus("Copied the teams as a team file. Paste it into a text file to edit or share it.", false);
        }

        void Take(string json, string verb, bool quiet)
        {
            var problems = new List<string>();
            TeamPack pack = Parse(json, problems);
            if (pack == null || pack.IsEmpty)
            {
                SetStatus("That isn't a team file, so nothing changed.", true, quiet);
                return;
            }
            _downloaded = pack;
            Write(DownloadFile, pack);
            _d.Save.teamDataChecked = DateTime.UtcNow.Ticks;
            SaveStore.Save(_d.Save);
            Apply();
            string summary = verb + ": " + pack.clubs.Count + " clubs";
            if (pack.playerNames.Count > 0) summary += ", " + pack.playerNames.Count + " player names";
            if (pack.squad.Count > 0) summary += ", a squad of " + pack.squad.Count;
            if (problems.Count > 0) summary += ". Skipped " + problems.Count + " bad " + (problems.Count == 1 ? "entry" : "entries");
            SetStatus(summary + ".", false);
            _d.RaiseSaveChanged();
        }

        // ------------------------------------------------------------------ your edits

        /// <summary>Your edit of one club; it sits on top of any team file.</summary>
        public static ClubEntry EditOf(string id)
        {
            foreach (ClubEntry e in _edits.clubs)
                if (e.id == id) return e;
            return null;
        }

        public void SetEdit(ClubEntry entry)
        {
            if (entry == null || Clubs.ById(entry.id) == null) return;
            _edits.clubs.RemoveAll(e => e.id == entry.id);
            _edits.clubs.Add(entry);
            _edits = TeamPacks.Clean(_edits);
            Write(EditsFile, _edits);
            Apply();
            SetStatus("Saved " + Clubs.ById(entry.id).Name + ".", false);
        }

        /// <summary>Drops your edit of one club, back to the team file or the built-in club.</summary>
        public void ResetClub(string id)
        {
            _edits.clubs.RemoveAll(e => e.id == id);
            Write(EditsFile, _edits);
            Apply();
            SetStatus("Reset " + Clubs.ById(id)?.Name + ".", false);
        }

        /// <summary>Back to the built-in teams: no edits, no team file, no web address.</summary>
        public void ResetAll()
        {
            if (Busy)
            {
                StopCoroutine(_fetch);
                _fetch = null;
            }
            _edits = new TeamPack();
            _downloaded = null;
            Write(EditsFile, null);
            Write(DownloadFile, null);
            _d.Save.teamDataUrl = "";
            _d.Save.teamDataChecked = 0;
            SaveStore.Save(_d.Save);
            Apply();
            SetStatus("Back to the built-in teams.", false);
            _d.RaiseSaveChanged();
        }

        void SetStatus(string text, bool error, bool quiet = false)
        {
            if (quiet && error)
            {
                // A background check that fails says nothing; the saved file keeps working.
                Debug.Log("Top Corner: team file check failed. " + text);
                return;
            }
            Status = text;
            StatusIsError = error;
            Changed?.Invoke();
        }
    }
}
