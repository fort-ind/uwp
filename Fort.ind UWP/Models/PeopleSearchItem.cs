namespace Fort.ind_UWP
{
    public sealed class PeopleSearchItem : SearchItem
    {
        public PeopleSearchItem(string query, string title)
            : base(title, AppConstants.CategorySocial, AppConstants.NavigationSocial)
        {
            Query = query;
            Icon = "";
        }

        public string Query { get; private set; }
    }
}
