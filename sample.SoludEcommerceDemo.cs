using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SolidEcommerceDemo
{
    // ==========================================
    // 2. OPEN/CLOSED & 3. LISKOV SUBSTITUTION
    // ==========================================
    public interface IShippingStrategy
    {
        double CalculateShipping(double orderAmount);
    }

    public class GroundShipping : IShippingStrategy
    {
        public double CalculateShipping(double orderAmount) => 5.99;
    }

    // OCP: Extended system by adding Express shipping without altering GroundShipping
    public class ExpressShipping : IShippingStrategy
    {
        public double CalculateShipping(double orderAmount) => 15.49;
    }

    // LSP: Safely substitutes IShippingStrategy without throwing unexpected errors
    public class FreePromotionalShipping : IShippingStrategy
    {
        public double CalculateShipping(double orderAmount) => 0.00;
    }

    // ==========================================
    // 4. INTERFACE SEGREGATION PRINCIPLE (ISP)
    // ==========================================
    public interface IEmailNotification
    {
        void SendEmail(string recipient, string message);
    }

    public interface ISmsNotification
    {
        void SendSms(string phoneNumber, string message);
    }

    // Lean implementation focusing only on Email
    public class CustomerNotifier : IEmailNotification
    {
        public void SendEmail(string recipient, string message)
        {
            Console.WriteLine($"[Email] Sent to {recipient}: {message}");
        }
    }

    // ==========================================
    // 5. DEPENDENCY INVERSION PRINCIPLE (DIP)
    // ==========================================
    public interface IPaymentGateway
    {
        bool ProcessPayment(double amount);
    }

    public class StripeGateway : IPaymentGateway
    {
        public bool ProcessPayment(double amount)
        {
            Console.WriteLine($"[Stripe] Successfully charged ${amount:F2}");
            return true;
        }
    }

    public class PayPalGateway : IPaymentGateway
    {
        public bool ProcessPayment(double amount)
        {
            Console.WriteLine($"[PayPal] Successfully processed ${amount:F2}");
            return true;
        }
    }

    // ==========================================
    // 1. SINGLE RESPONSIBILITY PRINCIPLE (SRP)
    // ==========================================

    // Responsibility: Pure Business Math
    public class PriceCalculator
    {
        public double CalculateTotal(double itemTotal, IShippingStrategy shippingStrategy)
        {
            double tax = itemTotal * 0.10; // 10% tax
            double shipping = shippingStrategy.CalculateShipping(itemTotal);
            return itemTotal + tax + shipping;
        }
    }

    // Responsibility: Data Persistence
    public class OrderRepository
    {
        public void SaveToDatabase(string orderId, double finalAmount)
        {
            Console.WriteLine($"[Database] Order {orderId} saved with total amount ${finalAmount:F2}");
        }
    }

    // Responsibility: Orchestrating the workflow (High-Level Policy)
    public class OrderProcessor
    {
        private readonly PriceCalculator _calculator;
        private readonly OrderRepository _repository;
        private readonly IPaymentGateway _paymentGateway;       // DIP: Depends on abstraction
        private readonly IEmailNotification _emailNotifier;     // ISP: Depends on granular interface

        // All dependencies are injected via constructor
        public OrderProcessor(
            PriceCalculator calculator,
            OrderRepository repository,
            IPaymentGateway paymentGateway,
            IEmailNotification emailNotifier)
        {
            _calculator = calculator;
            _repository = repository;
            _paymentGateway = paymentGateway;
            _emailNotifier = emailNotifier;
        }

        public void CompleteCheckout(string orderId, double itemTotal, IShippingStrategy shippingStrategy, string customerEmail)
        {
            Console.WriteLine($"--- Processing Checkout for Order: {orderId} ---");

            // 1. Calculate price
            double finalTotal = _calculator.CalculateTotal(itemTotal, shippingStrategy);

            // 2. Process Money
            bool paymentSuccess = _paymentGateway.ProcessPayment(finalTotal);

            if (paymentSuccess)
            {
                // 3. Persist Data
                _repository.SaveToDatabase(orderId, finalTotal);

                // 4. Alert Customer
                _emailNotifier.SendEmail(customerEmail, $"Your order {orderId} for ${finalTotal:F2} is confirmed!");
            }

            Console.WriteLine("-------------------------------------------\n");
        }
    }

    // ==========================================
    // DEMO EXECUTION
    // ==========================================
    class Program
    {
        static void Main(string[] args)
        {
            // Set up our single purpose actors (SRP)
            var calculator = new PriceCalculator();
            var repository = new OrderRepository();
            var notifier = new CustomerNotifier();

            // Scenario A: Standard Checkout using Stripe & Express Shipping
            IPaymentGateway stripe = new StripeGateway();
            IShippingStrategy expressShipping = new ExpressShipping();

            var processorA = new OrderProcessor(calculator, repository, stripe, notifier);
            processorA.CompleteCheckout("ORD-1001", 100.00, expressShipping, "alice@example.com");

            // Scenario B: Swapping components flawlessly (DIP & LSP & OCP in action)
            // We switch to PayPal and Free Shipping without modifying a single line of code inside OrderProcessor!
            IPaymentGateway paypal = new PayPalGateway();
            IShippingStrategy freeShipping = new FreePromotionalShipping();

            var processorB = new OrderProcessor(calculator, repository, paypal, notifier);
            processorB.CompleteCheckout("ORD-2002", 250.00, freeShipping, "bob@example.com");
        }
    }
}