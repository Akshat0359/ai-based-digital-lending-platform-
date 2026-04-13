using VelocityCredit.Domain.Entities.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Analytics;

public class FinancialStatementConfiguration : IEntityTypeConfiguration<FinancialStatement>
{
    public void Configure(EntityTypeBuilder<FinancialStatement> b)
    {
        b.ToTable("FinancialStatements");
        b.HasKey(x => x.Id);

        b.Property(x => x.TotalIncome).HasPrecision(18, 2);
        b.Property(x => x.TotalExpenses).HasPrecision(18, 2);
        b.Property(x => x.NetSavings).HasPrecision(18, 2);
        b.Property(x => x.AverageMonthlyIncome).HasPrecision(18, 2);
        b.Property(x => x.AverageMonthlyExpenses).HasPrecision(18, 2);
        b.Property(x => x.RecurringExpenseTotal).HasPrecision(18, 2);
        b.Property(x => x.SavingsRate).HasPrecision(5, 2);
        b.Property(x => x.IncomeStabilityScore).HasPrecision(5, 2);

        b.Property(x => x.IncomeBreakdown).HasColumnType("nvarchar(max)");
        b.Property(x => x.ExpenseBreakdown).HasColumnType("nvarchar(max)");
        b.Property(x => x.MonthlyTrends).HasColumnType("nvarchar(max)");
        b.Property(x => x.TopExpenseCategories).HasColumnType("nvarchar(max)");

        b.HasIndex(x => x.TransactionLogId).IsUnique();

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
