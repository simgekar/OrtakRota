using System.ComponentModel.DataAnnotations;

namespace OrtakRota.Api.Dtos;

// Yönetim paneli özet sayıları
public class AdminStatsDto
{
    public int UserCount { get; set; }
    public int AdminCount { get; set; }
    public int LockedUserCount { get; set; }
    public int TripCount { get; set; }
    public int PlaceCount { get; set; }
    public int ExpenseCount { get; set; }
    public decimal TotalExpenseAmount { get; set; }
    public int ChecklistItemCount { get; set; }
}

// Yönetim panelindeki kullanıcı satırı
public class AdminUserDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public bool IsLocked { get; set; }
    public int TripCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Kullanıcı detayı: üyesi olduğu geziler ve oradaki rolü
public class AdminUserDetailDto : AdminUserDto
{
    public List<AdminUserTripDto> Trips { get; set; } = new();
}

public class AdminUserTripDto
{
    public int TripId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

// Kullanıcının site rolünü değiştirme: { "role": "Admin" } ya da { "role": "User" }
public class UpdateUserRoleDto
{
    [Required(ErrorMessage = "Rol zorunludur.")]
    [RegularExpression("^(Admin|User)$", ErrorMessage = "Rol 'Admin' ya da 'User' olmalıdır.")]
    public string Role { get; set; } = string.Empty;
}

// Hesabı askıya alma / açma: { "isLocked": true }
public class LockUserDto
{
    [Required(ErrorMessage = "Kilit bilgisi zorunludur.")]
    public bool? IsLocked { get; set; }
}

public class RoleDto
{
    public string Name { get; set; } = string.Empty;
    public int UserCount { get; set; }
}

// Yönetim panelindeki gezi satırı
public class AdminTripDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string OwnerEmail { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int MemberCount { get; set; }
    public int PlaceCount { get; set; }
    public int ExpenseCount { get; set; }
    public decimal TotalExpenseAmount { get; set; }
    public DateTime CreatedAt { get; set; }
}
