using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels;

/// <summary>
/// Mục chọn giá trị/nhãn dùng chung cho các ComboBox lọc và form trong ViewModel.
/// </summary>
public sealed record SelectOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Lớp nền MVVM kế thừa ObservableObject của CommunityToolkit.Mvvm, giữ trạng thái thông báo và cổng LoadData dùng chung.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuccess))]
    private string? _successMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);

    protected void ClearMessages()
    {
        ErrorMessage = null;
        SuccessMessage = null;
    }

    public virtual void LoadData() { }
}
