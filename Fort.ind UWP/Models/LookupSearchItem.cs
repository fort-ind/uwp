namespace Fort.ind_UWP
{
    public sealed class LookupSearchItem : SearchItem
    {
        public LookupSearchItem(SocialLookupTarget target)
            : base(LocalizedStrings.Format(target.Kind == SocialLookupKind.Handle ? "SearchLookupHandleFormat" : "SearchLookupLink",
                                           target.Display),
                   AppConstants.CategorySocial, AppConstants.NavigationSocial)
        {
            Target = target;
            Category = target.Kind == SocialLookupKind.Handle ? LocalizedStrings.Get("SearchLookupCategory") : target.Display;
            Icon = target.Kind == SocialLookupKind.Handle ? "" : "";
        }

        public SocialLookupTarget Target { get; private set; }
    }
}
