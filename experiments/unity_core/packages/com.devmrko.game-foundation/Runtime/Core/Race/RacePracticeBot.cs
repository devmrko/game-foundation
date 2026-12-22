using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Practice AI input policy separated from race authority rules so bots can be swapped independently.
    /// </summary>
    public static class RacePracticeBot
    {
        public static Dictionary<string, object> NextInput(RacerState bot, int seq, RacerState player = null)
        {
            var targetY = ((int)(bot.X / 750.0)) % 2 == 0 ? -55.0 : 55.0;
            var steerY = RaceCollision2D.Clamp((targetY - bot.Y) / 36.0, -1.0, 1.0);
            var ahead = player != null ? bot.X - player.X : 0.0;
            var throttle = ahead > 420.0 ? 0.86 : (ahead > 180.0 ? 0.93 : 0.98);
            return new Dictionary<string, object>
            {
                ["type"] = "input",
                ["seq"] = seq,
                ["x"] = throttle,
                ["y"] = steerY,
                ["skill"] = bot.Cooldown <= 0.0 && (seq % 45 == 0) && ahead < 260.0,
                ["item"] = !string.IsNullOrEmpty(bot.Item) && (seq % 28 == 0)
            };
        }
    }
}
