using System;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage
    {
        private Action<AudioPlaybackSnapshot> _audioHandler;

        private void AddAudioHandler(EventHookups handlers)
        {
            handlers.Add(() =>
                         {
                             _audioHandler = OnAudioChanged;
                             AudioPlayerService.Subscribe(_audioHandler);
                         },
                         () => AudioPlayerService.Unsubscribe(_audioHandler),
                         () => OnAudioChanged(AudioPlayerService.Current));
        }

        private void OnAudioChanged(AudioPlaybackSnapshot snapshot)
        {
            try
            {
                if (snapshot.State != AudioPlaybackState.None)
                {
                    if (AudioPlayerHost == null) FindName("AudioPlayerHost");
                    AudioPlayerHost.Visibility = Visibility.Visible;
                }
                else if (AudioPlayerHost != null)
                {
                    AudioPlayerHost.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not show the audio player", ex);
            }
        }
    }
}
