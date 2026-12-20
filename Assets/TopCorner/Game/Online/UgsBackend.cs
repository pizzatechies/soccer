#if TOPCORNER_ONLINE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using Unity.Services.Leaderboards.Models;
using Unity.Services.Moderation;
using Unity.Services.Moderation.Models;

namespace TopCorner.Game
{
    /// <summary>
    /// Online services through Unity Gaming Services: anonymous sign-in (optionally linked to a Unity
    /// account), Cloud Save for the save, and Leaderboards for the best free-kick run. Compiled only when
    /// the TOPCORNER_ONLINE switch is on (menu: Top Corner > Online services > Turn on).
    /// </summary>
    public sealed class UgsBackend : IOnlineBackend
    {
        public const string SaveKey = "save";
        public const string BestRunBoard = "best-run";

        bool _ready;

        public bool Available => true;
        public bool SignedIn => _ready && AuthenticationService.Instance.IsSignedIn;
        public bool Linked => SignedIn && AuthenticationService.Instance.PlayerInfo?.GetUnityId() != null;
        public string PlayerName => SignedIn ? AuthenticationService.Instance.PlayerName ?? "" : "";
        public string PlayerId => SignedIn ? AuthenticationService.Instance.PlayerId ?? "" : "";

        public async Task ReportAsync(string playerId, string reason)
        {
            if (!SignedIn) await SignInAsync();
            IModerationService moderation = Moderation.Instance;
            await moderation.ReportPlayer(moderation.NewReport(playerId, new ReportReason(reason)));
        }

        public async Task SignInAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized) await UnityServices.InitializeAsync();
            _ready = true;
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            if (string.IsNullOrEmpty(AuthenticationService.Instance.PlayerName)) await AuthenticationService.Instance.GetPlayerNameAsync();
        }

        public async Task LinkAccountAsync()
        {
            if (!SignedIn) await SignInAsync();
            IPlayerAccountService accounts = PlayerAccountService.Instance;
            if (!accounts.IsSignedIn)
            {
                var done = new TaskCompletionSource<bool>();
                void Ok() => done.TrySetResult(true);
                void Fail(RequestFailedException e) => done.TrySetException(e);
                accounts.SignedIn += Ok;
                accounts.SignInFailed += Fail;
                try
                {
                    await accounts.StartSignInAsync();
                    await done.Task;
                }
                finally
                {
                    accounts.SignedIn -= Ok;
                    accounts.SignInFailed -= Fail;
                }
            }
            try
            {
                await AuthenticationService.Instance.LinkWithUnityAsync(accounts.AccessToken);
            }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                // That Unity account already has a player (from another device): switch to it, so its save comes down.
                AuthenticationService.Instance.SignOut(true);
                await AuthenticationService.Instance.SignInWithUnityAsync(accounts.AccessToken);
            }
        }

        public async Task<string> LoadSaveAsync()
        {
            var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { SaveKey });
            return items.TryGetValue(SaveKey, out var item) ? item.Value.GetAs<string>() : null;
        }

        public Task SaveAsync(string json)
        {
            return CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { SaveKey, json } });
        }

        public Task SubmitBestAsync(int score) => LeaderboardsService.Instance.AddPlayerScoreAsync(BestRunBoard, score);

        public async Task<List<RankRow>> TopAsync(int count)
        {
            LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(BestRunBoard, new GetScoresOptions { Limit = count });
            string me = AuthenticationService.Instance.PlayerId;
            var rows = new List<RankRow>();
            foreach (LeaderboardEntry e in page.Results) rows.Add(Row(e, me));
            return rows;
        }

        public async Task<RankRow?> MineAsync()
        {
            try
            {
                LeaderboardEntry e = await LeaderboardsService.Instance.GetPlayerScoreAsync(BestRunBoard);
                return Row(e, AuthenticationService.Instance.PlayerId);
            }
            catch (LeaderboardsException e) when (e.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                return null;
            }
        }

        static RankRow Row(LeaderboardEntry e, string me) => new RankRow
        {
            Rank = e.Rank + 1, // the service counts from 0
            Name = string.IsNullOrEmpty(e.PlayerName) ? "Player" : e.PlayerName,
            Score = (int)Math.Round(e.Score),
            Me = e.PlayerId == me,
        };
    }
}
#endif
