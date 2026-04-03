using System;
using System.Collections.Generic;
namespace LegacyRenewalApp;

public class DiscountService : IDiscountService
{
    public decimal CalculateDiscount(Customer customer, SubscriptionPlan plan, int seatCount,
        decimal baseAmount, bool useLoyaltyPoints, out string discountNotes)
    {
        var notesList = new List<string>();
        decimal totalDiscount = 0m;

        var(segmentDiscount, segmentNote) = customer.Segment switch
        {
            "Silver" => (baseAmount * 0.05m, "silver discount"),
            "Gold" => (baseAmount * 0.10m, "gold discount"),
            "Platinum" => (baseAmount * 0.15m, "platinum discount"),
            "Education" when plan.IsEducationEligible => (baseAmount * 0.20m, "education discount"),
            _ => (0m, null)
        };
        if (segmentNote != null) { totalDiscount += segmentDiscount; notesList.Add(segmentNote); }

        var(loyaltyDiscount, loyaltyNote) = customer.YearsWithCompany switch
        {
            >= 5 => (baseAmount * 0.07m, "long-term loyalty discount"),
            >= 2 => (baseAmount * 0.03m, "basic loyalty discount"),
            _ => (0m, null)
        };
        if (loyaltyNote != null) { totalDiscount += loyaltyDiscount; notesList.Add(loyaltyNote); }

        var (seatsDiscount, seatsNote) = seatCount switch
        {
            >= 50 => (baseAmount * 0.12m, "large team discount"),
            >= 20 => (baseAmount * 0.08m, "medium team discount"),
            >= 10 => (baseAmount * 0.04m, "small team discount"),
            _ => (0m, null)
        };
        if (seatsNote != null) { totalDiscount += seatsDiscount; notesList.Add(seatsNote); }
        
        if (useLoyaltyPoints && customer.LoyaltyPoints > 0)
        {
            int pointsToUse = customer.LoyaltyPoints > 200 ? 200 : customer.LoyaltyPoints;
            totalDiscount += pointsToUse;
            notesList.Add($"loyalty points used: {pointsToUse}");
        }
        discountNotes = notesList.Count > 0 ? string.Join("; ", notesList) + "; " : string.Empty;
        return totalDiscount;
    }
}
