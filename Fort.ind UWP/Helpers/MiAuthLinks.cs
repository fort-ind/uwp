using System;

namespace Fort.ind_UWP
{
    public static class MiAuthLinks
    {
        public static Uri Approve(string session, string appName, string permissions)
        {
            return new Uri($"https://{MisskeyAuthService.InstanceHost}/miauth/{Uri.EscapeDataString(session)}" +
                           $"?name={Uri.EscapeDataString(appName)}" +
                           $"&permission={permissions}");
        }

        public static Uri Check(string session)
        {
            return new Uri($"https://{MisskeyAuthService.InstanceHost}/api/miauth/{Uri.EscapeDataString(session)}/check");
        }
    }
}
