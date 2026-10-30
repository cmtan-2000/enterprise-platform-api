using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EnterprisePlatform.Domain.Entities
{
    public class CustomerWelcomeNotification
    {
        public Guid Id { get; private set; }

        public Guid CustomerId { get; private set; }

        public string Email { get; private set; } = string.Empty;

        public DateTime CreatedAtUtc { get; private set; }

        private CustomerWelcomeNotification()
        {
        }

        public CustomerWelcomeNotification(Guid customerId, string email)
        {
            Id = Guid.NewGuid();
            CustomerId = customerId;
            Email = email;
            CreatedAtUtc = DateTime.UtcNow;
        }
    }
}