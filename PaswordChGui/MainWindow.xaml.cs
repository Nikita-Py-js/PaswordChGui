using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PaswordChGui.Models;
using PaswordChGui.ViewModels;

namespace PaswordChGui
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            VersionLabel.Text = "Версия " + typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            DataContext = new MainViewModel();
        }

        private void UserRow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Space || !(sender is ListViewItem row) || !row.IsKeyboardFocused)
                return;
            e.Handled = true;
            if (!e.IsRepeat && row.DataContext is UserItem user && user.CanChange)
                user.IsSelected = !user.IsSelected;
        }

        private void ListViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var item = sender as ListViewItem;
            if (item == null) return;

            var user = item.DataContext as UserItem;
            if (user == null || !user.CanChange) return; // Защищённых не трогаем

            // Проверяем, попал ли клик прямо в CheckBox
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null && !(dep is CheckBox))
            {
                dep = VisualTreeHelper.GetParent(dep);
            }

            // Если кликнули прямо по чекбоксу, пусть он сам обработает (чтобы не было двойного клика)
            if (dep is CheckBox) return;

            // Иначе переключаем состояние вручную
            user.IsSelected = !user.IsSelected;
            e.Handled = true; // Останавливаем дальнейшее распространение клика
        }
    }
}
