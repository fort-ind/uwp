using Windows.Foundation.Metadata;

namespace Fort.ind_UWP
{
    internal static class ApiContracts
    {
        private const string Universal = "Windows.Foundation.UniversalApiContract";

        public static bool Has1709 { get; } = ApiInformation.IsApiContractPresent(Universal, 5);

        public static bool Has1803 { get; } = ApiInformation.IsApiContractPresent(Universal, 6);

        public static bool Has1809 { get; } = ApiInformation.IsApiContractPresent(Universal, 7);
    }
}
