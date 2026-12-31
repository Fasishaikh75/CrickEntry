using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using RegLink.Domain.Enums;

namespace RegLink.Web.Areas.Admin.Models;

public sealed class TournamentFormViewModel
{
    public int? TournamentId { get; set; }

    [Required(ErrorMessage = "Tournament name is required.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 150 characters.")]
    [Display(Name = "Tournament Name")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 100, ErrorMessage = "Edition must be between 1 and 100.")]
    [Display(Name = "Edition Number (1st, 2nd, 3rd...)")]
    public int EditionNumber { get; set; } = 1;

    [Required(ErrorMessage = "Venue is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Venue must be between 2 and 200 characters.")]
    [Display(Name = "Venue / Ground")]
    public string Venue { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Start Date (optional)")]
    public DateOnly? StartDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "End Date (optional)")]
    public DateOnly? EndDate { get; set; }

    public bool HasExistingLogo { get; set; }

    [Display(Name = "Tournament Logo (optional, JPG/PNG/WEBP, max 2 MB)")]
    public IFormFile? LogoFile { get; set; }

    [Display(Name = "Remove current tournament logo")]
    public bool RemoveLogo { get; set; }
}

public sealed class LinkFormViewModel
{
    public int? LinkId { get; set; }
    public string? Slug { get; set; }
    public bool HasExistingBanner { get; set; }
    public string? PublicUrl { get; set; }

    [Required(ErrorMessage = "Select a tournament.")]
    [Display(Name = "Tournament")]
    public int TournamentId { get; set; }

    [Required(ErrorMessage = "Link title is required.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Title must be between 3 and 150 characters.")]
    [Display(Name = "Link Title")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Details (shown with exact line breaks: dates, venue, fee, rules, prizes, contact)")]
    public string Details { get; set; } = string.Empty;

    [Display(Name = "Opens At (IST, optional)")]
    public DateTime? OpensAtIst { get; set; }

    [Required(ErrorMessage = "Expiry date and time are required.")]
    [Display(Name = "Expires At (IST)")]
    public DateTime ExpiresAtIst { get; set; }

    [Display(Name = "Open for registrations")]
    public bool IsOpen { get; set; } = true;

    [Range(1, 50000, ErrorMessage = "Max registrations must be at least 1.")]
    [Display(Name = "Max Registrations (optional)")]
    public int? MaxRegistrations { get; set; }

    [Display(Name = "Age Categories (one per line)")]
    public string AgeCategoriesRaw { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Age Calculated On Date (optional)")]
    public DateOnly? AgeOnDate { get; set; }

    [Required(ErrorMessage = "Enter at least one T-shirt size.")]
    [Display(Name = "T-shirt Sizes (comma separated)")]
    public string TshirtSizesRaw { get; set; } = "XS,S,M,L,XL,XXL,3XL";

    [Display(Name = "ID Document Mode")]
    public IdDocMode IdDocMode { get; set; } = IdDocMode.Required;

    [StringLength(80, ErrorMessage = "Label must be 80 characters or fewer.")]
    [Display(Name = "ID Document Label")]
    public string IdDocLabel { get; set; } = "Aadhaar card";

    [Range(1, 3650, ErrorMessage = "Auto-purge days must be between 1 and 3650.")]
    [Display(Name = "Auto-Delete ID Docs N Days After Expiry (optional)")]
    public int? PurgeDocsAfterDays { get; set; }

    [Display(Name = "Logo Selection")]
    public string LogoSource { get; set; } = "tournament";

    [Display(Name = "Upload Custom Logo (JPG/PNG/WEBP, max 2 MB)")]
    public IFormFile? BannerFile { get; set; }

    [Display(Name = "Remove current custom logo")]
    public bool RemoveBanner { get; set; }

    public string TournamentIdsWithLogo { get; set; } = string.Empty;

    public IEnumerable<SelectListItem> TournamentOptions { get; set; } = [];
}
