using System;
using System.Threading;
using Windows.Networking.Connectivity;

namespace Fort.ind_UWP
{
    public enum DataSaverChoice
    {
        Automatic,
        On,
        Off
    }

    public static class DataSaverService
    {
        private static volatile bool s_isMetered;

        private static volatile bool s_isKnown;

        private static int s_isWatching;

        public static event EventHandler Changed;

        public static DataSaverChoice Choice
        {
            get { return AppSettings.ReadEnum(AppConstants.SettingDataSaver, DataSaverChoice.Automatic); }
        }

        public static bool IsOn
        {
            get
            {
                var choice = Choice;
                return choice == DataSaverChoice.On || (choice == DataSaverChoice.Automatic && IsMetered);
            }
        }

        private static bool IsMetered
        {
            get
            {
                if (!s_isKnown)
                {
                    WatchNetwork();
                    s_isKnown = true;
                    s_isMetered = ReadMetered();
                }

                return s_isMetered;
            }
        }

        public static void SetChoice(DataSaverChoice choice)
        {
            AppSettings.Write(AppConstants.SettingDataSaver, choice.ToString());
        }

        public static string PictureUrl(string url)
        {
            return IsOn ? SocialLinks.SmallPictureUrl(url) ?? url : url;
        }

        private static void WatchNetwork()
        {
            if (Interlocked.Exchange(ref s_isWatching, 1) == 1) return;

            try
            {
                NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
            }
            catch (Exception ex)
            {
                AppLog.Error("DataSaverService: could not watch the connection", ex);
            }
        }

        private static void OnNetworkStatusChanged(object sender)
        {
            s_isKnown = false;

            try
            {
                Changed?.Invoke(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLog.Error("DataSaverService: a connection handler failed", ex);
            }
        }

        private static bool ReadMetered()
        {
            try
            {
                var connection = NetworkInformation.GetInternetConnectionProfile();
                var cost = connection == null ? null : connection.GetConnectionCost();
                if (cost == null) return false;

                return cost.NetworkCostType == NetworkCostType.Fixed
                       || cost.NetworkCostType == NetworkCostType.Variable
                       || cost.Roaming
                       || cost.OverDataLimit;
            }
            catch (Exception ex)
            {
                AppLog.Error("DataSaverService: could not read what the connection costs", ex);
                return false;
            }
        }
    }
}
