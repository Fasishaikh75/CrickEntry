using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Application.Validators;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;

namespace RegLink.UnitTests;

public sealed class PhoneNormalizerTests
{
    [Theory]
    [InlineData("9876543210", "9876543210", true)]
    [InlineData("+91 98765 43210", "9876543210", true)]
    [InlineData("098765-43210", "9876543210", true)]
    [InlineData("919876543210", "9876543210", true)]
    [InlineData("5876543210", "5876543210", false)] // Must start with 6-9
    [InlineData("987654321", "987654321", false)]   // Too short
    [InlineData("98765432101", "98765432101", false)] // Too long
    public void NormalizeAndValidate_Works(string raw, string expectedNormalized, bool expectedValid)
    {
        var normalized = PhoneNormalizer.Normalize(raw);
        Assert.Equal(expectedNormalized, normalized);
        Assert.Equal(expectedValid, PhoneNormalizer.IsValidIndianMobile(normalized));
    }
}

public sealed class LinkStatusAndGraceTests
{
    private static readonly DateTime Now = new(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ComputeStatus_ReturnsExpectedStates()
    {
        Assert.Equal(LinkStatus.Closed, LinkStatusCalculator.ComputeStatus(false, null, Now.AddDays(1), 50, 0, Now));
        Assert.Equal(LinkStatus.Upcoming, LinkStatusCalculator.ComputeStatus(true, Now.AddHours(2), Now.AddDays(1), 50, 0, Now));
        Assert.Equal(LinkStatus.Expired, LinkStatusCalculator.ComputeStatus(true, null, Now.AddMinutes(-1), 50, 0, Now));
        Assert.Equal(LinkStatus.Full, LinkStatusCalculator.ComputeStatus(true, null, Now.AddDays(1), 50, 50, Now));
        Assert.Equal(LinkStatus.Open, LinkStatusCalculator.ComputeStatus(true, null, Now.AddDays(1), 50, 49, Now));
    }

    [Fact]
    public void GraceWindow_AllowsPreExpiryFormLoadWithin120Seconds()
    {
        var expiresAt = Now;
        var submitAt = Now.AddSeconds(90);
        var loadedBeforeExpiry = Now.AddMinutes(-5);
        var loadedAfterExpiry = Now.AddSeconds(5);

        Assert.True(LinkStatusCalculator.CanAcceptSubmission(true, null, expiresAt, 100, 10, submitAt, loadedBeforeExpiry, 120));
        Assert.False(LinkStatusCalculator.CanAcceptSubmission(true, null, expiresAt, 100, 10, submitAt, loadedAfterExpiry, 120));
        Assert.False(LinkStatusCalculator.CanAcceptSubmission(true, null, expiresAt, 100, 10, Now.AddSeconds(121), loadedBeforeExpiry, 120));
    }

    [Fact]
    public void ParseAgeCategories_HandlesAllFormats()
    {
        var (ok, rules, err) = LinkStatusCalculator.ParseAgeCategories("Under-19: 8-19\nSenior: 40+\nJunior: -15\nOpen");
        Assert.True(ok, err);
        Assert.Equal(4, rules.Count);
        Assert.Equal((8, 19), (rules[0].MinAge, rules[0].MaxAge));
        Assert.Equal((40, (int?)null), (rules[1].MinAge, rules[1].MaxAge));
        Assert.Equal(((int?)null, 15), (rules[2].MinAge, rules[2].MaxAge));
        Assert.Equal(((int?)null, (int?)null), (rules[3].MinAge, rules[3].MaxAge));
    }

    [Fact]
    public void ParseAgeCategories_RejectsDuplicatesAndInvalidRanges()
    {
        Assert.False(LinkStatusCalculator.ParseAgeCategories("Open\nopen").Ok);
        Assert.False(LinkStatusCalculator.ParseAgeCategories("Bad: 30-20").Ok);
    }
}

public sealed class AgeAndValidatorTests
{
    private static PublicRegistrationInput ValidInput() => new()
    {
        BelongsFrom = "Baramati",
        Taluka = "Baramati",
        FullName = "रोहित पाटील",
        PlayerRole = "Batsman",
        DateOfBirth = new DateOnly(2009, 5, 10),
        AgeCategory = "Under-19",
        PlayedBefore = null,
        ContactNo = "+91 98765 43210",
        HasCricHeroes = false,
        Address = "Gandhi Chowk, Baramati, Pune",
        TshirtName = "R. PATIL",
        TshirtNumber = 7,
        TshirtSize = "M",
        LowerWaistSize = 32m,
        LowerHeight = 40m,
        ConsentGiven = true
    };

    private static PublicRegistrationContext Context(int edition) => new(
        edition,
        [
            new AgeCategoryRule { Name = "Under-19", MinAge = 8, MaxAge = 19 },
            new AgeCategoryRule { Name = "Open", MinAge = 20, MaxAge = 45 }
        ],
        new DateOnly(2027, 2, 10),
        ["S", "M", "L", "XL"],
        IdDocMode.Optional,
        "Aadhaar card",
        new DateOnly(2027, 1, 1));

    [Fact]
    public void AgeCalculator_RespectsBirthdayNotYetReached()
    {
        var dob = new DateOnly(2009, 5, 10);
        Assert.Equal(17, AgeCalculator.CalculateCompletedYears(dob, new DateOnly(2027, 5, 9)));
        Assert.Equal(18, AgeCalculator.CalculateCompletedYears(dob, new DateOnly(2027, 5, 10)));
    }

    [Fact]
    public void Validator_Edition1_AllowsNullPlayedBefore_Edition2_RequiresIt()
    {
        var input = ValidInput();
        Assert.True(new PublicRegistrationValidator(Context(1)).Validate(input).IsValid);

        var ed2 = new PublicRegistrationValidator(Context(2)).Validate(input);
        Assert.False(ed2.IsValid);
        Assert.Contains(ed2.Errors, e => e.PropertyName == nameof(PublicRegistrationInput.PlayedBefore));

        input.PlayedBefore = true;
        Assert.True(new PublicRegistrationValidator(Context(2)).Validate(input).IsValid);
    }

    [Fact]
    public void Validator_AllowsEmptyBelongsFrom_RequiresCity()
    {
        var input = ValidInput();
        input.BelongsFrom = "";
        Assert.True(new PublicRegistrationValidator(Context(1)).Validate(input).IsValid);

        input.Taluka = "";
        var res = new PublicRegistrationValidator(Context(1)).Validate(input);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.PropertyName == nameof(PublicRegistrationInput.Taluka) && e.ErrorMessage.Contains("city", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validator_RejectsCategoryMismatch_BadTshirtName_MissingCricHeroesMobile()
    {
        var input = ValidInput();
        input.AgeCategory = "Open"; // Player is 17 on 2027-02-10
        input.TshirtName = "R@123!";
        input.HasCricHeroes = true;
        input.CricHeroesMobile = "123";

        var result = new PublicRegistrationValidator(Context(1)).Validate(input);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(PublicRegistrationInput.AgeCategory));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(PublicRegistrationInput.TshirtName));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(PublicRegistrationInput.CricHeroesMobile));
    }
}

public sealed class SecurityAndExportHelperTests
{
    [Theory]
    [InlineData("=CMD('calc')", "'=CMD('calc')")]
    [InlineData("+1+2", "'+1+2")]
    [InlineData("-100", "'-100")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tformula", "'\tformula")]
    [InlineData("Normal Name", "Normal Name")]
    [InlineData("रोहित पाटील", "रोहित पाटील")]
    public void ExcelSanitizer_GuardsFormulaInjection(string input, string expected)
    {
        Assert.Equal(expected, ExcelSanitizer.Sanitize(input));
    }

    [Fact]
    public void IstTime_ConvertsUtcToIstOffset530()
    {
        var utc = new DateTime(2027, 1, 1, 6, 30, 0, DateTimeKind.Utc);
        var ist = IstTime.ToIst(utc);
        Assert.Equal(new DateTime(2027, 1, 1, 12, 0, 0), ist);
        Assert.Equal(utc, IstTime.FromIstToUtc(ist));
    }

    [Fact]
    public void SlugGenerator_ProducesUrlSafeRandomStrings()
    {
        var s1 = SlugGenerator.Generate(10);
        var s2 = SlugGenerator.Generate(10);
        Assert.Equal(10, s1.Length);
        Assert.NotEqual(s1, s2);
        Assert.All(s1, c => Assert.True(char.IsLetterOrDigit(c)));
    }
}
