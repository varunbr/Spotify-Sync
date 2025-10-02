using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Spotify_Sync.Views
{
    /// <summary>
    /// Interaction logic for PlaylistDetailWindow.xaml
    /// </summary>
    public partial class PlaylistDetailWindow : Window
    {
        public PlaylistDetailWindow()
        {
            InitializeComponent();
        }
    }

    public class ZeroToVisibilityConverter : IValueConverter
    {
        public static ZeroToVisibilityConverter Instance { get; } = new ZeroToVisibilityConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int count)
            {
                return count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}