using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>
    /// Default stable of eight horses for the 사계 마장 sample, and a card builder.
    /// Ability values come from the tuned plan demo (Speed, Stamina, Kick, Break).
    /// </summary>
    public static class HorseRaceCatalog
    {
        public static List<HorseProfile> DefaultStable()
        {
            return new List<HorseProfile>
            {
                Horse(1, "새벽바람", RunningStyle.Leader, JockeyStyle.RailHugger, "한결", 0.995, 0.92, 0.5, 0.8, 0.6, 0.4, 1400),
                Horse(2, "늙은 등대", RunningStyle.Stalker, JockeyStyle.Balanced, "도윤", 0.99, 1.03, 0.6, 0.8, 0.9, 0.8, 2000),
                Horse(3, "은방울", RunningStyle.Closer, JockeyStyle.Patient, "서하", 1.005, 0.98, 1.0, 0.55, 0.4, 0.5, 1800),
                Horse(4, "무쇠발굽", RunningStyle.Midpack, JockeyStyle.Balanced, "강목", 0.995, 1.0, 0.8, 0.8, 0.8, 0.5, 1600),
                Horse(5, "회오리", RunningStyle.Midpack, JockeyStyle.EarlyMover, "유진", 1.005, 0.95, 0.85, 0.7, 0.5, 0.6, 1600),
                Horse(6, "달개비", RunningStyle.Closer, JockeyStyle.Balanced, "보람", 1.0, 1.0, 0.9, 0.75, 0.6, 0.4, 1800),
                Horse(7, "모래시계", RunningStyle.Stalker, JockeyStyle.RailHugger, "지안", 1.0, 0.97, 0.7, 0.85, 0.7, 0.7, 1600),
                Horse(8, "구름다리", RunningStyle.Closer, JockeyStyle.Patient, "태오", 1.005, 1.02, 0.85, 0.7, 0.5, 0.6, 1800)
            };
        }

        /// <summary>
        /// Builds a card. Each horse's hidden condition (±spread) is drawn from the card seed, which is
        /// separate from the race seed so the condition is fixed before predictions open.
        /// </summary>
        public static RaceCard CreateCard(string raceId, long cardSeed, IEnumerable<HorseProfile> horses = null, double distance = 1600.0,
            TrackSurface surface = TrackSurface.Turf, TrackGoing going = TrackGoing.Good, double conditionSpread = 0.025)
        {
            var card = new RaceCard { RaceId = raceId, Distance = distance, Surface = surface, Going = going };
            foreach (var horse in horses ?? DefaultStable()) card.Horses.Add(horse.Clone());
            var rng = new DeterministicRandom(cardSeed ^ 0x5DEECE66DL);
            card.Horses.Sort((a, b) => a.Number.CompareTo(b.Number));
            foreach (var horse in card.Horses)
            {
                card.Condition[horse.Number] = (rng.NextDouble() * 2.0 - 1.0) * conditionSpread;
            }
            return card;
        }

        private static HorseProfile Horse(int number, string name, RunningStyle style, JockeyStyle jockey, string jockeyName,
            double speed, double stamina, double kick, double brk, double guts, double smarts, double distance)
        {
            return new HorseProfile
            {
                Number = number,
                Name = name,
                Style = style,
                Jockey = jockey,
                JockeyName = jockeyName,
                Speed = speed,
                Stamina = stamina,
                Kick = kick,
                Break = brk,
                Guts = guts,
                Smarts = smarts,
                PreferredDistance = distance
            };
        }
    }
}
