using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Domains;

public class SnappShopProduct :
    Entity,
    IEntityHasIsActive
{
    #region Constructor
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    public SnappShopProduct() : base()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
        IsActive = true;
    }
    #endregion /Constructor

    [Required]
    public string UniqId { get; set; }

    [Required]
    public string Title { get; set; }

    [AllowNull]
    public string? TitleEn { get; set; }

    [Required]
    public string ProductId { get; set; }

    [Required]
    public long ProductNumber { get; set; }

    [Required]
    public string ParentProductId { get; set; }

    [AllowNull]
    public string? Sku { get; set; }

    [Required]
    public string Link { get; set; }

    [Required]
    public string CategoryId { get; set; }

    [Required]
    public string CategoryTitle { get; set; }

    [AllowNull]
    public string? WarrantyId { get; set; }

    [AllowNull]
    public string? WarrantyTitle { get; set; }

    [AllowNull]
    public string? Color { get; set; }

    public bool IsActive { get; set; }
}
