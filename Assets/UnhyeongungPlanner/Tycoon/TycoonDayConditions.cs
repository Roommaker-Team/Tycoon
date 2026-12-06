namespace Unhyeongung.Tycoon
{
    internal readonly struct TycoonDayConditions
    {
        public enum Season { Autumn, Winter, Spring, Summer }
        public enum Weather { Clear, Cloudy, Windy, Rain, Snow }

        private const int DaysPerSeason = 10;
        private const int DaysPerWeatherCycle = 3;
        public readonly Season CurrentSeason;
        public readonly Weather CurrentWeather;

        private TycoonDayConditions(Season season, Weather weather)
        {
            CurrentSeason = season;
            CurrentWeather = weather;
        }

        public bool HasFallenLeaves => CurrentSeason == Season.Autumn;

        public float LitterInterval
        {
            get
            {
                float interval = CurrentSeason is Season.Spring or Season.Autumn ? 26f : 56f;
                return CurrentWeather is Weather.Windy or Weather.Rain ? interval * .75f : interval;
            }
        }

        public string Label
        {
            get
            {
                string season = CurrentSeason switch
                {
                    Season.Autumn => "가을",
                    Season.Winter => "겨울",
                    Season.Spring => "봄",
                    _ => "여름"
                };
                string weather = CurrentWeather switch
                {
                    Weather.Cloudy => "흐림",
                    Weather.Windy => "바람",
                    Weather.Rain => "비",
                    Weather.Snow => "눈",
                    _ => "맑음"
                };
                return $"{season} · {weather}";
            }
        }

        public static TycoonDayConditions ForDay(int day)
        {
            int index = day - 1;
            var season = (Season)(index / DaysPerSeason % 4);
            int dayInSeason = index % DaysPerSeason;
            var weather = (dayInSeason % DaysPerWeatherCycle) switch
            {
                0 => Weather.Clear,
                1 => Weather.Cloudy,
                _ => season switch
                {
                    Season.Autumn or Season.Spring => Weather.Windy,
                    Season.Winter => Weather.Snow,
                    _ => Weather.Rain
                }
            };
            return new TycoonDayConditions(season, weather);
        }
    }
}
