namespace LegacyRenewalApp;

public interface IDiscountService
{
    decimal CalculateDiscount(Customer customer, SubscriptionPlan plan, int seatCount, 
        decimal baseAmount, bool useLoyaltyPoints, out string discountNotes);
}