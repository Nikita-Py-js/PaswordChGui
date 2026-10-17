using PaswordChGui.Infrastructure;

namespace PaswordChGui.Models
{
    /// <summary>Строка из emails.csv для отображения в списке.</summary>
    public class UserItem : ObservableObject
    {
        public string Username { get; set; }
        public string Email { get; set; }

        private bool _isProtected;
        public bool IsProtected
        {
            get => _isProtected;
            set
            {
                if (SetProperty(ref _isProtected, value))
                    OnPropertyChanged(nameof(CanChange));
            }
        }

        /// <summary>Защищённый логин — менять нельзя.</summary>
        public bool CanChange => !IsProtected;

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }
}