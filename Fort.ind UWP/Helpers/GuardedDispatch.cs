using System;
using Windows.UI.Core;

namespace Fort.ind_UWP
{
    internal static class GuardedDispatch
    {
        public static void RunGuarded(this CoreDispatcher dispatcher, string failure, Action action)
        {
            RunGuarded(dispatcher, CoreDispatcherPriority.Normal, failure, action);
        }

        public static async void RunGuarded(this CoreDispatcher dispatcher, CoreDispatcherPriority priority, string failure, Action action)
        {
            try
            {
                await dispatcher.RunAsync(priority, () =>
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
