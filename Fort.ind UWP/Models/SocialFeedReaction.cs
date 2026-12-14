using System;

namespace Fort.ind_UWP
{
    public sealed class SocialFeedReaction
    {
        public SocialFeedReaction(string key, Uri imageUri)
        {
            Key = key;
            ImageUri = imageUri;
            Count = 1;
        }

        public string Key { get; private set; }

        public Uri ImageUri { get; private set; }

        public int Count { get; set; }

        public string Text
        {
            get { return SocialReactions.Normalize(Key) ?? Key ?? ""; }
        }

        public string SpokenName
        {
            get { return SocialReactions.SpokenName(Key); }
        }
    }
}
