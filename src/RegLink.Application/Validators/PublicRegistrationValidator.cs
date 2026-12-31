using System.Text.RegularExpressions;
using FluentValidation;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;

namespace RegLink.Application.Validators;

public sealed partial class PublicRegistrationValidator : AbstractValidator<PublicRegistrationInput>
{
    public PublicRegistrationValidator(PublicRegistrationContext ctx)
    {
        RuleFor(x => x.Taluka)
            .Must(v => TrimLen(v) is >= 2 and <= 100)
            .WithMessage("Enter your city (2–100 characters).");

        RuleFor(x => x.FullName)
            .Must(v => TrimLen(v) is >= 3 and <= 100)
            .WithMessage("Enter your full name (3–100 characters).");

        RuleFor(x => x.PlayerRole)
            .Must(v => PlayerRoleValues.All.Contains((v ?? string.Empty).Trim(), StringComparer.Ordinal))
            .WithMessage("Select a valid player role.");

        RuleFor(x => x.DateOfBirth)
            .NotNull().WithMessage("Enter your date of birth.")
            .DependentRules(() =>
            {
                RuleFor(x => x.DateOfBirth!.Value)
                    .Must(dob => dob <= ctx.TodayIst)
                    .WithMessage("Date of birth cannot be in the future.")
                    .Must(dob =>
                    {
                        var age = AgeCalculator.CalculateCompletedYears(dob, ctx.AgeOnDate);
                        return age is >= 8 and <= 80;
                    })
                    .WithMessage($"Player age must be between 8 and 80 years (calculated as of {ctx.AgeOnDate:dd MMM yyyy}).");
            });

        var allowedCategories = ctx.AgeCategories.Count > 0
            ? ctx.AgeCategories
            : [new AgeCategoryRule { Name = "Open" }];

        RuleFor(x => x.AgeCategory)
            .Must(cat => allowedCategories.Any(c => string.Equals(c.Name, (cat ?? string.Empty).Trim(), StringComparison.Ordinal)))
            .WithMessage("Select a valid age category from the list.")
            .DependentRules(() =>
            {
                RuleFor(x => x)
                    .Must(input =>
                    {
                        if (!input.DateOfBirth.HasValue) return true;
                        var rule = allowedCategories.FirstOrDefault(c =>
                            string.Equals(c.Name, (input.AgeCategory ?? string.Empty).Trim(), StringComparison.Ordinal));
                        if (rule is null) return true;
                        var age = AgeCalculator.CalculateCompletedYears(input.DateOfBirth.Value, ctx.AgeOnDate);
                        return AgeCalculator.MatchesCategory(age, rule);
                    })
                    .OverridePropertyName(nameof(PublicRegistrationInput.AgeCategory))
                    .WithMessage(input =>
                    {
                        var rule = allowedCategories.FirstOrDefault(c =>
                            string.Equals(c.Name, (input.AgeCategory ?? string.Empty).Trim(), StringComparison.Ordinal));
                        if (rule is null || !input.DateOfBirth.HasValue)
                        {
                            return "Date of birth does not match the selected age category.";
                        }
                        var age = AgeCalculator.CalculateCompletedYears(input.DateOfBirth.Value, ctx.AgeOnDate);
                        return $"Your age ({age} on {ctx.AgeOnDate:dd MMM yyyy}) does not match the '{rule.Name}' category.";
                    });
            });

        if (ctx.EditionNumber >= 2)
        {
            RuleFor(x => x.PlayedBefore)
                .NotNull()
                .WithMessage("Please tell us whether you have played this tournament before.");
        }

        RuleFor(x => x.ContactNo)
            .Must(v => PhoneNormalizer.IsValidIndianMobile(PhoneNormalizer.Normalize(v)))
            .WithMessage("Enter a valid 10-digit Indian mobile number (starting with 6–9).");

        When(x => x.HasCricHeroes, () =>
        {
            RuleFor(x => x.CricHeroesMobile)
                .Must(v => PhoneNormalizer.IsValidIndianMobile(PhoneNormalizer.Normalize(v)))
                .WithMessage("Enter a valid 10-digit CricHeroes registered mobile number.");
        });

        RuleFor(x => x.Achievements)
            .Must(v => string.IsNullOrEmpty(v) || v.Trim().Length <= 1000)
            .WithMessage("Achievements must be 1000 characters or fewer.");

        RuleFor(x => x.Address)
            .Must(v => TrimLen(v) is >= 5 and <= 300)
            .WithMessage("Enter your full address (5–300 characters).");

        RuleFor(x => x.TshirtName)
            .Must(v =>
            {
                var trimmed = (v ?? string.Empty).Trim();
                return trimmed.Length is >= 2 and <= 15 && TshirtNameRegex().IsMatch(trimmed);
            })
            .WithMessage("T-shirt name must be 2–15 characters (letters, spaces, and dots only).");

        RuleFor(x => x.TshirtNumber)
            .NotNull().WithMessage("Enter a T-shirt back number (0–999).")
            .InclusiveBetween(0, 999).WithMessage("T-shirt number must be between 0 and 999.");

        RuleFor(x => x.TshirtSize)
            .Must(v => ctx.TshirtSizes.Contains((v ?? string.Empty).Trim(), StringComparer.Ordinal))
            .WithMessage("Select a valid T-shirt size from the list.");

        RuleFor(x => x.LowerWaistSize)
            .NotNull().WithMessage("Enter your lower waist size in inches.")
            .InclusiveBetween(20m, 60m).WithMessage("Waist size must be between 20 and 60 inches.");

        RuleFor(x => x.LowerHeight)
            .NotNull().WithMessage("Enter your lower length/height in inches.")
            .InclusiveBetween(25m, 50m).WithMessage("Lower length/height must be between 25 and 50 inches.");

        RuleFor(x => x.ConsentGiven)
            .Equal(true)
            .WithMessage("You must agree to the registration consent statement before submitting.");
    }

    private static int TrimLen(string? value) => (value ?? string.Empty).Trim().Length;

    [GeneratedRegex(@"^[A-Za-z .]+$")]
    private static partial Regex TshirtNameRegex();
}
