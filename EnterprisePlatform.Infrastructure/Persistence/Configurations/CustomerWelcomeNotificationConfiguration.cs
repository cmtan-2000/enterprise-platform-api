using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterprisePlatform.Infrastructure.Persistence.Configurations
{
    public class CustomerWelcomeNotificationConfiguration : IEntityTypeConfiguration<CustomerWelcomeNotification>
    {
        public void Configure(EntityTypeBuilder<CustomerWelcomeNotification> builder)
        {
            builder.ToTable("CustomerWelcomeNotifications");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Email)
                .HasMaxLength(320)
                .IsRequired();

            builder.Property(x => x.CreatedAtUtc)
                .IsRequired();

            builder.HasIndex(x => x.CustomerId)
                .IsUnique();
        }
    }
}