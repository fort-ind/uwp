using System.Globalization;

namespace Fort.ind_UWP
{
    public static class UnreadText
    {
        private const int Largest = 99;

        public static string Short(int count)
        {
            return count > Largest
                   ? Largest.ToString(CultureInfo.CurrentCulture) + "+"
                   : count.ToString(CultureInfo.CurrentCulture);
        }
    }
}
