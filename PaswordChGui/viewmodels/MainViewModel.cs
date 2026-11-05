using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using PaswordChGui.Infrastructure;
using PaswordChGui.Models;
using PaswordChGui.Services;

namespace PaswordChGui.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        private readonly PipeClient _pipe = new PipeClient();

        public MainViewModel()
        {
            // Инициализация команд
            PingCommand = new AsyncRelayCommand(DoPingAsync, () => !IsBusy);
            ChangeOwnCommand = new AsyncRelayCommand(DoChangeOwnAsync, () => !IsBusy);
            RefreshCommand = new AsyncRelayCommand(DoRefreshAsync, () => !IsBusy);
            RunSelectedCommand = new AsyncRelayCommand(DoRunSelectedAsync, () => !IsBusy);
            SelectAllCommand = new RelayCommand(_ => SelectAll(true));
            DeselectAllCommand = new RelayCommand(_ => SelectAll(false));
            SortCommand = new RelayCommand(param => SortUsers(param as string));
            CopyPasswordCommand = new RelayCommand(obj => CopyPasswordToClipboard(obj as string));

            // Коллекции
            Users = new ObservableCollection<UserItem>();
            RunResults = new ObservableCollection<ChangeResult>();

            // Настройка представления для поиска и сортировки
            UsersView = CollectionViewSource.GetDefaultView(Users);
            UsersView.Filter = FilterUsers;
            UsersView.SortDescriptions.Add(new SortDescription("Username", ListSortDirection.Ascending));

            CurrentUser = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            SetStatusWarn("Проверка связи со службой...");

            _ = DoRefreshAsync();
        }

        // ==================== Свойства ====================

        private string _currentUser;
        public string CurrentUser { get => _currentUser; set => SetProperty(ref _currentUser, value); }

        private string _roleText = "Определяется...";
        public string RoleText { get => _roleText; set => SetProperty(ref _roleText, value); }

        private bool _isManager;
        public bool IsManager { get => _isManager; set => SetProperty(ref _isManager, value); }

        private string _pingStatus = "Не проверено";
        public string PingStatus { get => _pingStatus; set => SetProperty(ref _pingStatus, value); }

        private string _nextRunText = "—";
        public string NextRunText { get => _nextRunText; set => SetProperty(ref _nextRunText, value); }

        private string _intervalDaysText = "—";
        public string IntervalDaysText { get => _intervalDaysText; set => SetProperty(ref _intervalDaysText, value); }

        private string _statusMessage = "Готово";
        public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

        private Brush _statusDotBrush = Brushes.Gray;
        public Brush StatusDotBrush { get => _statusDotBrush; set => SetProperty(ref _statusDotBrush, value); }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (SetProperty(ref _isBusy, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        // --- Свой пароль ---

        private bool _hasOwnResult;
        public bool HasOwnResult { get => _hasOwnResult; set => SetProperty(ref _hasOwnResult, value); }

        private string _ownResultMessage = "";
        public string OwnResultMessage { get => _ownResultMessage; set => SetProperty(ref _ownResultMessage, value); }

        private string _ownResultPassword = "";
        public string OwnResultPassword { get => _ownResultPassword; set => SetProperty(ref _ownResultPassword, value); }

        private Brush _ownResultColor = Brushes.Black;
        public Brush OwnResultColor { get => _ownResultColor; set => SetProperty(ref _ownResultColor, value); }

        // --- Список пользователей ---

        public ObservableCollection<UserItem> Users { get; }
        public ICollectionView UsersView { get; }

        private string _searchText = "";
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    UsersView.Refresh();
                    OnPropertyChanged(nameof(SelectedCountText));
                }
            }
        }

        public int SelectedCount => Users.Count(u => u.IsSelected && u.CanChange);
        public int TotalCount => Users.Count;
        public string SelectedCountText => $"Выбрано: {SelectedCount} из {TotalCount}";

        // --- Результаты массовой смены ---

        public ObservableCollection<ChangeResult> RunResults { get; }

        private bool _hasRunResults;
        public bool HasRunResults { get => _hasRunResults; set => SetProperty(ref _hasRunResults, value); }

        private string _runSummary = "";
        public string RunSummary { get => _runSummary; set => SetProperty(ref _runSummary, value); }

        // ==================== Команды ====================

        public AsyncRelayCommand PingCommand { get; }
        public AsyncRelayCommand ChangeOwnCommand { get; }
        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand RunSelectedCommand { get; }
        public RelayCommand SelectAllCommand { get; }
        public RelayCommand DeselectAllCommand { get; }
        public RelayCommand SortCommand { get; }
        public RelayCommand CopyPasswordCommand { get; }

        // ==================== Логика: Поиск и Сортировка ====================

        private bool FilterUsers(object item)
        {
            if (item is UserItem user)
            {
                if (string.IsNullOrWhiteSpace(SearchText)) return true;
                var query = SearchText.Trim().ToLowerInvariant();
                return (user.Username != null && user.Username.ToLowerInvariant().Contains(query)) ||
                       (user.Email != null && user.Email.ToLowerInvariant().Contains(query));
            }
            return false;
        }

        private void SortUsers(string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return;

            var currentSort = UsersView.SortDescriptions.FirstOrDefault();
            var direction = ListSortDirection.Ascending;

            if (currentSort != null && currentSort.PropertyName == propertyName)
            {
                direction = currentSort.Direction == ListSortDirection.Ascending
                    ? ListSortDirection.Descending
                    : ListSortDirection.Ascending;
            }

            UsersView.SortDescriptions.Clear();
            UsersView.SortDescriptions.Add(new SortDescription(propertyName, direction));
        }

        private void SelectAll(bool value)
        {
            // Выбираем только тех, кто виден в данный момент (после фильтрации поиска)
            foreach (var u in UsersView.Cast<UserItem>())
            {
                if (u.CanChange)
                    u.IsSelected = value;
            }
            OnPropertyChanged(nameof(SelectedCount));
            OnPropertyChanged(nameof(SelectedCountText));
            CommandManager.InvalidateRequerySuggested();
        }

        private void OnUserPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(UserItem.IsSelected))
            {
                OnPropertyChanged(nameof(SelectedCount));
                OnPropertyChanged(nameof(SelectedCountText));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private void CopyPasswordToClipboard(string password)
        {
            if (string.IsNullOrEmpty(password)) return;
            try
            {
                Clipboard.SetText(password);
                SetStatusOk("Пароль скопирован в буфер обмена");
            }
            catch (Exception ex)
            {
                SetStatusError("Ошибка копирования: " + ex.Message);
            }
        }

        // ==================== Основные операции ====================

        private async Task DoRefreshAsync()
        {
            IsBusy = true;
            SetStatusWarn("Обновление...");

            try
            {
                var data = await Task.Run(() => LoadFromDisk()).ConfigureAwait(true);

                RoleText = data.RoleText;
                IsManager = data.IsManager;
                IntervalDaysText = data.IntervalDaysText;
                NextRunText = data.NextRunText;

                Users.Clear();
                if (data.Users != null)
                {
                    foreach (var u in data.Users)
                    {
                        u.PropertyChanged += OnUserPropertyChanged;
                        Users.Add(u);
                    }
                }

                UsersView.Refresh();

                OnPropertyChanged(nameof(TotalCount));
                OnPropertyChanged(nameof(SelectedCount));
                OnPropertyChanged(nameof(SelectedCountText));

                await DoPingAsync().ConfigureAwait(true);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task DoPingAsync()
        {
            if (!IsBusy) SetStatusWarn("Проверка связи...");
            try
            {
                var res = await _pipe.PingAsync().ConfigureAwait(true);

                if (res.Ok)
                {
                    PingStatus = "Служба отвечает";
                    SetStatusOk("Служба отвечает, всё в порядке");
                }
                else
                {
                    PingStatus = "Служба недоступна";
                    SetStatusError("Служба недоступна: " + res.Error);
                }
            }
            catch (TimeoutException)
            {
                PingStatus = "Служба не запущена";
                SetStatusError("Служба PaswordChService не запущена. Запустите её командой: sc start PaswordChService");
            }
            catch (Exception ex)
            {
                PingStatus = "Ошибка";
                SetStatusError("Ошибка: " + ex.Message);
            }
        }

        private async Task DoChangeOwnAsync()
        {
            IsBusy = true;
            HasOwnResult = false;
            SetStatusWarn("Смена своего пароля...");
            try
            {
                var res = await _pipe.ChangeAsync(null).ConfigureAwait(true);

                if (res.Success)
                {
                    OwnResultColor = new SolidColorBrush(Color.FromRgb(5, 150, 105));
                    OwnResultMessage = "Пароль успешно изменён:";
                    OwnResultPassword = res.NewPassword;
                    SetStatusOk("Ваш пароль успешно изменён");
                }
                else
                {
                    OwnResultColor = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                    OwnResultMessage = "Ошибка: " + res.Error;
                    OwnResultPassword = "";
                    SetStatusError("Ошибка: " + res.Error);
                }
            }
            catch (Exception ex)
            {
                OwnResultColor = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                OwnResultMessage = "Ошибка: " + ex.Message;
                OwnResultPassword = "";
                SetStatusError("Ошибка: " + ex.Message);
            }
            finally
            {
                HasOwnResult = true;
                IsBusy = false;
            }
        }

        private async Task DoRunSelectedAsync()
        {
            var selected = Users.Where(u => u.IsSelected && u.CanChange).ToList();

            if (selected.Count == 0)
            {
                MessageBox.Show(
                    "Не выбрано ни одного пользователя.\n\n" +
                    "Поставьте галочки в списке и повторите.",
                    "PaswordCh",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var preview = string.Join("\n", selected.Take(15).Select(u => "• " + u.Username));
            if (selected.Count > 15)
                preview += "\n• ... и ещё " + (selected.Count - 15);

            var plural = selected.Count == 1 ? "пользователя" : "пользователей";
            var message = string.Format(
                "Сменить пароли для {0} {1}?\n\n" +
                "{2}\n\n" +
                "Что произойдёт:\n" +
                "• Пароли выбранных пользователей будут изменены прямо сейчас.\n" +
                "• Каждый получит письмо с новым паролем или одноразовой ссылкой.\n" +
                "• Результаты будут сохранены в ZIP-архив.\n" +
                "• Отменить действие после запуска нельзя.\n\n" +
                "Продолжить?",
                selected.Count, plural, preview);

            var answer = MessageBox.Show(
                message,
                "Подтверждение массовой смены",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                SetStatusWarn("Массовая смена отменена");
                return;
            }

            IsBusy = true;
            HasRunResults = false;
            RunResults.Clear();
            RunSummary = "";
            SetStatusWarn("Смена паролей выбранным...");

            try
            {
                var users = selected.Select(u => u.Username).ToArray();
                var run = await _pipe.RunAsync(users).ConfigureAwait(true);

                if (!string.IsNullOrEmpty(run.FatalError))
                {
                    SetStatusError("Ошибка: " + run.FatalError);
                    MessageBox.Show(
                        "Не удалось выполнить смену:\n\n" + run.FatalError,
                        "Ошибка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                foreach (var r in run.Results)
                    RunResults.Add(r);

                int ok = run.Results.Count(r => r.Success);
                int err = run.Results.Count - ok;

                RunSummary = string.Format("Успешно: {0}   Ошибок: {1}", ok, err);
                HasRunResults = true;

                if (err == 0 && ok > 0)
                    SetStatusOk("Смена завершена. Успешно: " + ok);
                else if (ok > 0)
                    SetStatusWarn(string.Format("Завершено с ошибками. Успешно: {0}, ошибок: {1}", ok, err));
                else
                    SetStatusError("Смена не выполнена");

                await DoRefreshAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                SetStatusError("Ошибка: " + ex.Message);
                MessageBox.Show(
                    "Непредвиденная ошибка:\n\n" + ex.Message,
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        // ==================== Статус ====================

        private void SetStatusOk(string message)
        {
            StatusMessage = message;
            StatusDotBrush = new SolidColorBrush(Color.FromRgb(5, 150, 105));
        }

        private void SetStatusWarn(string message)
        {
            StatusMessage = message;
            StatusDotBrush = new SolidColorBrush(Color.FromRgb(255, 196, 0));
        }

        private void SetStatusError(string message)
        {
            StatusMessage = message;
            StatusDotBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
        }

        // ==================== Фоновое чтение с диска ====================

        private class IniSnapshot
        {
            public string RoleText;
            public bool IsManager;
            public string IntervalDaysText = "—";
            public string NextRunText = "—";
            public List<UserItem> Users;
        }

        private IniSnapshot LoadFromDisk()
        {
            var snap = new IniSnapshot();

            try
            {
                var ini = FindIni();
                if (ini == null)
                {
                    snap.RoleText = "my.ini не найден";
                    snap.IsManager = false;
                    return snap;
                }

                string roleText;
                bool isManager;
                DetectRole(ini, CurrentUser, out roleText, out isManager);

                snap.RoleText = roleText;
                snap.IsManager = isManager;

                var info = ReadNextRunInfo(ini);
                snap.IntervalDaysText = info.Item1;
                snap.NextRunText = info.Item2;

                if (isManager)
                    snap.Users = ReadUsersFromDisk(ini);
            }
            catch (Exception ex)
            {
                snap.RoleText = "Ошибка чтения my.ini: " + ex.Message;
                snap.IsManager = false;
            }

            return snap;
        }

        private static List<UserItem> ReadUsersFromDisk(string iniPath)
        {
            var list = new List<UserItem>();

            var csv = FindCsv();
            if (csv == null || !File.Exists(csv))
                return list;

            var protectedUsers = ReadProtectedUsers(iniPath);

            foreach (var raw in File.ReadAllLines(csv, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                var parts = line.Split(new[] { ';', ',' }, StringSplitOptions.None);
                if (parts.Length < 2) continue;

                var email = parts[0].Trim();
                var user = parts[1].Trim();
                if (user.Length == 0) continue;

                list.Add(new UserItem
                {
                    Username = user,
                    Email = email,
                    IsProtected = protectedUsers.Contains(user.ToLowerInvariant()),
                    IsSelected = false
                });
            }

            return list;
        }

        private static HashSet<string> ReadProtectedUsers(string iniPath)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (iniPath == null || !File.Exists(iniPath)) return result;

            string section = "";
            foreach (var raw in File.ReadAllLines(iniPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (!string.Equals(section, "Access", StringComparison.OrdinalIgnoreCase)) continue;

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line.Substring(0, eq).Trim();
                if (!string.Equals(key, "ProtectedUsers", StringComparison.OrdinalIgnoreCase)) continue;

                var val = line.Substring(eq + 1).Trim();
                foreach (var u in val.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var name = u.Trim();
                    if (name.Length > 0) result.Add(name.ToLowerInvariant());
                }
                break;
            }

            return result;
        }

        private static Tuple<string, string> ReadNextRunInfo(string ini)
        {
            try
            {
                int intervalDays = 30;
                string section = "";
                foreach (var raw in File.ReadAllLines(ini))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;

                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).Trim();
                        continue;
                    }
                    if (!string.Equals(section, "Service", StringComparison.OrdinalIgnoreCase)) continue;

                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    var key = line.Substring(0, eq).Trim();
                    if (string.Equals(key, "IntervalDays", StringComparison.OrdinalIgnoreCase))
                    {
                        int v;
                        if (int.TryParse(line.Substring(eq + 1).Trim(), out v) && v > 0)
                            intervalDays = v;
                        break;
                    }
                }

                var intervalText = intervalDays.ToString();

                var lastRunPath = FindLastRunFile();
                if (lastRunPath == null || !File.Exists(lastRunPath))
                    return Tuple.Create(intervalText, "—");

                var text = File.ReadAllText(lastRunPath).Trim();
                DateTime lastRun;
                if (!DateTime.TryParse(text, out lastRun))
                    return Tuple.Create(intervalText, "—");

                var next = lastRun.AddDays(intervalDays);
                var left = next - DateTime.Now;

                string nextText = left.TotalSeconds <= 0
                    ? "срок наступил"
                    : string.Format("{0}  (через {1} дн. {2} ч.)",
                        next.ToString("yyyy-MM-dd HH:mm"),
                        left.Days,
                        left.Hours);

                return Tuple.Create(intervalText, nextText);
            }
            catch
            {
                return Tuple.Create("—", "—");
            }
        }

        private static string FindIni()
        {
            var candidates = new[]
            {
                @"C:\Program Files\PaswordCh\my.ini",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "my.ini"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "my.ini"),
            };
            return candidates.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
        }

        private static string FindCsv()
        {
            var candidates = new[]
            {
                @"C:\Program Files\PaswordCh\emails.csv",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "emails.csv"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "emails.csv"),
            };
            return candidates.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
        }

        private static string FindLastRunFile()
        {
            var candidates = new[]
            {
                @"C:\Program Files\PaswordCh\Logs\lastrun.txt",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs", "lastrun.txt"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Logs", "lastrun.txt"),
            };
            return candidates.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
        }

        private static void DetectRole(string iniPath, string fullUser, out string roleText, out bool isManager)
        {
            var shortUser = fullUser.Contains("\\")
                ? fullUser.Substring(fullUser.IndexOf('\\') + 1)
                : fullUser;

            string managers = "", protectedUsers = "";
            string section = "";

            foreach (var raw in File.ReadAllLines(iniPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (!string.Equals(section, "Access", StringComparison.OrdinalIgnoreCase)) continue;

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line.Substring(0, eq).Trim();
                var val = line.Substring(eq + 1).Trim();

                if (string.Equals(key, "Managers", StringComparison.OrdinalIgnoreCase)) managers = val;
                if (string.Equals(key, "ProtectedUsers", StringComparison.OrdinalIgnoreCase)) protectedUsers = val;
            }

            bool m = Contains(managers, shortUser);
            bool p = Contains(protectedUsers, shortUser);

            isManager = m;

            if (m && p) roleText = "Менеджер (свой пароль защищён)";
            else if (m) roleText = "Менеджер";
            else if (p) roleText = "Защищённый логин";
            else roleText = "Обычный пользователь";
        }

        private static bool Contains(string list, string user)
        {
            if (string.IsNullOrWhiteSpace(list)) return false;
            return list.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Any(s => string.Equals(s, user, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Простой логгер GUI — пишет в %LocalAppData%\PaswordChGui\gui.log</summary>
    internal static class Logger
    {
        private static readonly object _lock = new object();
        private static readonly string _path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PaswordChGui", "gui.log");

        public static void Warn(string msg) { Write("WARN", msg); }
        public static void Info(string msg) { Write("INFO", msg); }
        public static void Error(string msg) { Write("ERROR", msg); }

        private static void Write(string level, string msg)
        {
            try
            {
                lock (_lock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_path));
                    File.AppendAllText(_path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                        " [" + level + "] " + msg + Environment.NewLine);
                }
            }
            catch { }
        }
    }
}