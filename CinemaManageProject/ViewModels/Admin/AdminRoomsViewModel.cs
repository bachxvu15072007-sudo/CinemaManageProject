using System.Collections.ObjectModel;
using System.Globalization;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels.Admin;

public sealed class SeatRowGroup
{
    public SeatRowGroup(string rowLabel, IEnumerable<SeatCellItem> seats)
    {
        RowLabel = rowLabel;
        Seats = new ObservableCollection<SeatCellItem>(seats);
    }

    public string RowLabel { get; }
    public ObservableCollection<SeatCellItem> Seats { get; }
}

public sealed partial class SeatCellItem : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusDisplay))]
    [NotifyPropertyChangedFor(nameof(VisualState))]
    private bool _isAvailable;

    [ObservableProperty]
    private bool _isSelected;

    public SeatCellItem(RoomSeatRow row)
    {
        SeatId = row.SeatId;
        RoomId = row.RoomId;
        RowLabel = row.RowLabel;
        SeatNumber = row.SeatNumber;
        SeatCode = row.SeatCode;
        SeatType = row.SeatType;
        PriceMultiplier = row.PriceMultiplier;
        _isAvailable = row.IsActive;
    }

    public int SeatId { get; }
    public int RoomId { get; }
    public string RowLabel { get; }
    public int SeatNumber { get; }
    public string SeatCode { get; }
    public string SeatType { get; }
    public decimal PriceMultiplier { get; }

    public bool IsCouple => SeatType == nameof(Models.SeatType.Couple);
    public string SeatTypeDisplay => FormatHelper.FormatSeatType(SeatType);
    public string MultiplierText => $"×{PriceMultiplier.ToString("0.00", CultureInfo.InvariantCulture)}";
    public string PositionText => $"Hàng {RowLabel} • Ghế số {SeatNumber}";
    public string StatusDisplay => IsAvailable ? "Khả dụng (Cho phép đặt)" : "Đang bảo trì (Không cho đặt)";
    public string VisualState => IsAvailable ? SeatType : "Maintenance";
}

/// <summary>
/// ViewModel Quản lý Phòng chiếu &amp; Sơ đồ Ghế cho Admin: xem phòng, kiểm tra đơn đặt theo ghế và bật/tắt bảo trì ghế.
/// </summary>
public sealed partial class AdminRoomsViewModel : ViewModelBase
{
    private int? _selectedRoomId;
    private int? _selectedSeatId;
    private bool _suppressRoomLoad;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRoom))]
    [NotifyPropertyChangedFor(nameof(RoomActionLabel))]
    private AdminRoomRow? _selectedRoom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedSeat))]
    [NotifyPropertyChangedFor(nameof(SeatActionLabel))]
    private SeatCellItem? _selectedSeat;

    [ObservableProperty]
    private string _seatMapHeader = "Sơ đồ Ghế";

    [ObservableProperty]
    private string _seatMapSubtitle = "Chọn một phòng bên trái để xem sơ đồ ghế.";

    [ObservableProperty]
    private string _seatOrdersSummaryText = string.Empty;

    public AdminRoomsViewModel()
    {
        LoadData();
    }

    public ObservableCollection<AdminRoomRow> Rooms { get; } = [];
    public ObservableCollection<SeatRowGroup> SeatRows { get; } = [];
    public ObservableCollection<SeatOrderRow> SeatOrders { get; } = [];

    public bool HasSelectedRoom => SelectedRoom is not null;
    public bool HasSelectedSeat => SelectedSeat is not null;
    public bool HasNoSeatOrders => HasSelectedSeat && SeatOrders.Count == 0;
    public string RoomActionLabel => SelectedRoom?.IsActive == true
        ? "Tạm đóng phòng chiếu"
        : "Mở lại phòng chiếu";
    public string SeatActionLabel => SelectedSeat?.IsAvailable == true
        ? "Đặt bảo trì (Không cho đặt)"
        : "Mở lại khả dụng (Available)";

    partial void OnSelectedRoomChanged(AdminRoomRow? value)
    {
        if (_suppressRoomLoad || value is null)
        {
            return;
        }

        if (_selectedRoomId != value.RoomId)
        {
            _selectedSeatId = null;
            ClearMessages();
        }

        _selectedRoomId = value.RoomId;
        ShowSelectedRoom(value);
    }

    partial void OnSelectedSeatChanged(SeatCellItem? value)
    {
        _selectedSeatId = value?.SeatId;
    }

    public override void LoadData()
    {
        int? preferredRoomId = _selectedRoomId ?? SelectedRoom?.RoomId;
        int? preferredSeatId = _selectedSeatId;

        Rooms.Clear();
        foreach (AdminRoomRow room in RoomData.LoadAllRooms())
        {
            Rooms.Add(room);
        }

        AdminRoomRow? target = preferredRoomId.HasValue
            ? Rooms.FirstOrDefault(r => r.RoomId == preferredRoomId.Value)
            : Rooms.FirstOrDefault();

        if (target is not null)
        {
            _selectedSeatId = preferredSeatId;
            _selectedRoomId = target.RoomId;
            _suppressRoomLoad = true;
            SelectedRoom = target;
            _suppressRoomLoad = false;
            ShowSelectedRoom(target);
        }
    }

    public void SelectSeat(SeatCellItem? seat)
    {
        ClearMessages();
        foreach (SeatRowGroup row in SeatRows)
        {
            foreach (SeatCellItem item in row.Seats)
            {
                item.IsSelected = ReferenceEquals(item, seat);
            }
        }

        SelectedSeat = seat;
        LoadSeatOrderHistory(seat);
    }

    public void ToggleSelectedSeatAvailable()
    {
        ClearMessages();
        if (SelectedSeat is null)
        {
            return;
        }

        bool targetAvailable = !SelectedSeat.IsAvailable;
        string code = SelectedSeat.SeatCode;
        SeatToggleResult result = RoomData.TrySetSeatActive(SelectedSeat.SeatId, targetAvailable, code);
        if (!result.Succeeded)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật trạng thái ghế.";
            return;
        }

        _selectedSeatId = SelectedSeat.SeatId;

        LoadData();
        SuccessMessage = targetAvailable
            ? $"Đã mở khả dụng (Available) cho ghế {code}."
            : $"Đã chuyển ghế {code} sang bảo trì (không cho đặt).";
    }

    public void ToggleSelectedRoomActive()
    {
        ClearMessages();
        if (SelectedRoom is null)
        {
            return;
        }

        bool targetActive = !SelectedRoom.IsActive;
        string roomName = SelectedRoom.Name;
        int roomId = SelectedRoom.RoomId;

        SeatToggleResult result = RoomData.TrySetRoomActive(roomId, targetActive);
        if (!result.Succeeded)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật trạng thái phòng chiếu.";
            return;
        }

        _selectedRoomId = roomId;
        LoadData();
        OnPropertyChanged(nameof(RoomActionLabel));
        SuccessMessage = targetActive
            ? $"Đã mở lại hoạt động cho {roomName}."
            : $"Đã tạm đóng {roomName} (không hiển thị trong danh sách mở bán).";
    }

    private void ShowSelectedRoom(AdminRoomRow room)
    {
        SeatRows.Clear();
        List<RoomSeatRow> seats = RoomData.LoadSeatsByRoom(room.RoomId);

        foreach (IGrouping<int, RoomSeatRow> rowGroup in seats.GroupBy(s => s.RowIndex).OrderBy(g => g.Key))
        {
            string label = rowGroup.First().RowLabel;
            SeatRows.Add(new SeatRowGroup(label, rowGroup.Select(s => new SeatCellItem(s))));
        }

        SeatMapHeader = $"Sơ đồ ghế — {room.Name}";
        SeatMapSubtitle = $"{room.RoomTypeDisplay} • {room.DimensionsText} • {room.SeatSummaryText}";

        SeatCellItem? seatToSelect = _selectedSeatId.HasValue
            ? SeatRows.SelectMany(r => r.Seats).FirstOrDefault(s => s.SeatId == _selectedSeatId.Value)
            : null;

        foreach (SeatRowGroup row in SeatRows)
        {
            foreach (SeatCellItem item in row.Seats)
            {
                item.IsSelected = ReferenceEquals(item, seatToSelect);
            }
        }

        SelectedSeat = seatToSelect;
        LoadSeatOrderHistory(seatToSelect);
    }

    private void LoadSeatOrderHistory(SeatCellItem? seat)
    {
        SeatOrders.Clear();
        if (seat is null)
        {
            SeatOrdersSummaryText = string.Empty;
            OnPropertyChanged(nameof(HasNoSeatOrders));
            return;
        }

        List<SeatOrderRow> orders = RoomData.LoadSeatOrders(seat.SeatId);
        foreach (SeatOrderRow order in orders)
        {
            SeatOrders.Add(order);
        }

        SeatOrdersSummaryText = orders.Count == 0
            ? $"Ghế {seat.SeatCode} chưa có đơn hàng nào đặt."
            : $"Tìm thấy {orders.Count} vé/đơn hàng gắn với ghế {seat.SeatCode}:";
        OnPropertyChanged(nameof(HasNoSeatOrders));
    }
}
