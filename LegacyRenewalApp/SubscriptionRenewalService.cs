using System;

namespace LegacyRenewalApp
{
    public class SubscriptionRenewalService
    {
        private readonly ICustomerRepository _customerRepository;
        private readonly ISubscriptionPlanRepository _subscriptionPlanRepository;
        private readonly ILegacyBillingGateway _legacyBillingGateway;
        private readonly IDiscountService _discountService;
        public SubscriptionRenewalService() : this(
            new CustomerRepository(),
            new SubscriptionPlanRepository(),
            new BillingGatewayAdapter(),
            new DiscountService())
        {}

        public SubscriptionRenewalService(ICustomerRepository customerRepository,
            ISubscriptionPlanRepository subscriptionPlanRepository,
            ILegacyBillingGateway legacyBillingGateway,
            IDiscountService discountService)
            
        {
            _customerRepository = customerRepository;
            _subscriptionPlanRepository = subscriptionPlanRepository;
            _legacyBillingGateway = legacyBillingGateway;
            _discountService = discountService;
        }
        private void Inputs(int customerId, string planCode, int seatCount, string paymentMethod)
        {
            if(customerId <= 0) throw new ArgumentException("Customer id must be positive");
            if(string.IsNullOrWhiteSpace(planCode)) throw new ArgumentException("Plan code is required");
            if(seatCount <= 0) throw new ArgumentException("Seat count must be positive");
            if(string.IsNullOrWhiteSpace(paymentMethod)) throw new ArgumentException("Payment method is required");
        }

        private decimal CalculateSupportFee(string planCode, bool includePremiumSupport, ref string notes)
        {
            if(!includePremiumSupport) return 0m;

            notes += "premium support included; ";
            return planCode switch
            {
                "START" => 250m,
                "PRO" => 400m,
                "ENTERPRISE" => 700m,
                _ => 0m
            };
        }
        private decimal CalculatePaymentFee(string method, decimal amountBeforeTax, ref string notes)
        {
            var (fee, noteToAdd) = method switch
            {
                "CARD" => (amountBeforeTax * 0.02m, "card payment fee; "),
                "BANK_TRANSFER" => (amountBeforeTax * 0.01m, "bank transfer fee; "),
                "PAYPAL" => (amountBeforeTax * 0.035m, "paypal fee; "),
                "INVOICE" => (0m, "invoice payment; "),
                _ => throw new ArgumentException("Unsupported payment method")
            };
            notes += noteToAdd;
            return fee;
        }
        private decimal GetTaxRate(string country)
        {
            return country switch
            {
                "Poland" => 0.23m,
                "Germany" => 0.19m,
                "Czech Republic" => 0.21m,
                "Norway" => 0.25m,
                _ => 0.2m
            };
        }
        public RenewalInvoice CreateRenewalInvoice(
            
            int customerId,
            string planCode,
            int seatCount,
            string paymentMethod,
            bool includePremiumSupport,
            bool useLoyaltyPoints)
        {
            Inputs(customerId, planCode, seatCount, paymentMethod);
            
            string normalizedPlanCode = planCode.Trim().ToUpperInvariant();
            string normalizedPaymentMethod = paymentMethod.Trim().ToUpperInvariant();
            
            var customer = _customerRepository.GetById(customerId);
            var plan = _subscriptionPlanRepository.GetByCode(normalizedPlanCode);

            if (!customer.IsActive)
            {
                throw new InvalidOperationException("Inactive customers cannot renew subscriptions");
            }
            decimal baseAmount = (plan.MonthlyPricePerSeat * seatCount * 12m) + plan.SetupFee;
            decimal discountAmount = _discountService.CalculateDiscount(
                customer, 
                plan, 
                seatCount, 
                baseAmount, 
                useLoyaltyPoints, 
                out string discountNotes);
            string notes = discountNotes;
            decimal subtotalAfterDiscount = baseAmount - discountAmount;
            if (subtotalAfterDiscount < 300m)
            {
                subtotalAfterDiscount = 300m;
                notes += "minimum discounted subtotal applied; ";
            }
            decimal supportFee = CalculateSupportFee(normalizedPlanCode, includePremiumSupport, ref notes);
            decimal paymentFee =
                CalculatePaymentFee(normalizedPaymentMethod, subtotalAfterDiscount + supportFee, ref notes);
            decimal taxRate = GetTaxRate(customer.Country);
            decimal taxBase = subtotalAfterDiscount + supportFee + paymentFee;
            decimal taxAmount = taxBase * taxRate;
            decimal finalAmount = taxBase + taxAmount;

            if (finalAmount < 500m)
            {
                finalAmount = 500m;
                notes += "minimum invoice amount applied; ";
            }
            var invoice = new RenewalInvoice
            {
                InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{customerId}-{normalizedPlanCode}",
                CustomerName = customer.FullName,
                PlanCode = normalizedPlanCode,
                PaymentMethod = normalizedPaymentMethod,
                SeatCount = seatCount,
                BaseAmount = Math.Round(baseAmount, 2, MidpointRounding.AwayFromZero),
                DiscountAmount = Math.Round(discountAmount, 2, MidpointRounding.AwayFromZero),
                SupportFee = Math.Round(supportFee, 2, MidpointRounding.AwayFromZero),
                PaymentFee = Math.Round(paymentFee, 2, MidpointRounding.AwayFromZero),
                TaxAmount = Math.Round(taxAmount, 2, MidpointRounding.AwayFromZero),
                FinalAmount = Math.Round(finalAmount, 2, MidpointRounding.AwayFromZero),
                Notes = notes.Trim(),
                GeneratedAt = DateTime.UtcNow
            };
            _legacyBillingGateway.SaveInvoice(invoice);
            if (!string.IsNullOrWhiteSpace(customer.Email))
            {
                string subject = "Subscription renewal invoice";
                string body =
                    $"Hello {customer.FullName}, your renewal for plan {normalizedPlanCode} " +
                    $"has been prepared. Final amount: {invoice.FinalAmount:F2}.";

                _legacyBillingGateway.SendEmail(customer.Email, subject, body);
            }
            return invoice;
        }
    }
}
