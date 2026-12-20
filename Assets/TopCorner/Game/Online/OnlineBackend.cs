using System.Collections.Generic;
using System.Threading.Tasks;

namespace TopCorner.Game
{
    /// <summary>One row of a leaderboard.</summary>
    public struct RankRow
    {
        public int Rank;
        public string Name;
        public int Score;
        public bool Me;
    }

    /// <summary>
    /// What the game needs from an online service: sign-in, one cloud save, and a best-run leaderboard.
    /// The game never depends on it: every call may fail, and the game carries on offline.
    /// </summary>
    public interface IOnlineBackend
    {
        /// <summary>False when this build has no online services (the switch is off).</summary>
        bool Available { get; }
        bool SignedIn { get; }
        /// <summary>True once the player has linked a Unity account, so progress follows them to other devices.</summary>
        bool Linked { get; }
        string PlayerName { get; }
        /// <summary>This player's id from sign-in, or empty when not signed in.</summary>
        string PlayerId { get; }

        Task SignInAsync();
        /// <summary>Opens the Unity account sign-in page and links that account to this player.</summary>
        Task LinkAccountAsync();
        /// <summary>The cloud save as JSON, or null when there is none.</summary>
        Task<string> LoadSaveAsync();
        Task SaveAsync(string json);
        Task SubmitBestAsync(int score);
        Task<List<RankRow>> TopAsync(int count);
        /// <summary>The player's own row, or null when they have no score yet.</summary>
        Task<RankRow?> MineAsync();
        /// <summary>Reports a player to the moderation service. reason is one of ReportReasons.ServiceReasons. Throws when it can't be sent.</summary>
        Task ReportAsync(string playerId, string reason);
    }

    /// <summary>The backend when online services are switched off: nothing is available.</summary>
    public sealed class OfflineBackend : IOnlineBackend
    {
        public bool Available => false;
        public bool SignedIn => false;
        public bool Linked => false;
        public string PlayerName => "";
        public string PlayerId => "";
        public Task SignInAsync() => Task.CompletedTask;
        public Task LinkAccountAsync() => Task.CompletedTask;
        public Task<string> LoadSaveAsync() => Task.FromResult<string>(null);
        public Task SaveAsync(string json) => Task.CompletedTask;
        public Task SubmitBestAsync(int score) => Task.CompletedTask;
        public Task<List<RankRow>> TopAsync(int count) => Task.FromResult(new List<RankRow>());
        public Task<RankRow?> MineAsync() => Task.FromResult<RankRow?>(null);
        public Task ReportAsync(string playerId, string reason) => Task.FromException(new System.InvalidOperationException("offline"));
    }
}
