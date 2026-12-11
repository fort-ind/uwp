using System;
using Windows.UI.Core;

namespace Fort.ind_UWP
{
    internal static class GuardedDispatch
    {
        public static async void RunGuarded(this CoreDispatcher dispatcher, string failure, Action action)
        {
            try
            {
                await dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error(failure, ex);
                    }
                });
            }
            catch (Exception ex)
            {
                AppLog.Error(failure, ex);
            }
        }
    }
}
