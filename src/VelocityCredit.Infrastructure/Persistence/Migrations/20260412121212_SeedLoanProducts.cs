using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VelocityCredit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedLoanProducts : Migration
    {
        // Deterministic GUIDs so re-running the seed is idempotent
        private static readonly Guid PersonalId  = new("11111111-0000-0000-0000-000000000001");
        private static readonly Guid BusinessId  = new("11111111-0000-0000-0000-000000000002");
        private static readonly Guid EducationId = new("11111111-0000-0000-0000-000000000003");
        private static readonly Guid EmergencyId = new("11111111-0000-0000-0000-000000000004");

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var now = "2026-01-01 00:00:00";

            // ── PERSONAL LOAN ─────────────────────────────────────────────────
            migrationBuilder.InsertData(
                table: "LoanProducts",
                columns: ["Id", "Name", "Code", "Type",
                          "Description",
                          "InterestRatePerAnnum", "ProcessingFeePercent",
                          "MinAmount", "MaxAmount",
                          "MinTenureMonths", "MaxTenureMonths",
                          "MinCibilScore", "MinMonthlyIncome", "MaxDebtToIncomeRatio",
                          "MinAgeYears", "MaxAgeYears",
                          "EligibilityCriteria", "RequiredDocumentTypes",
                          "PrepaymentPenaltyPercent", "LatePenaltyRatePerAnnum",
                          "GracePeriodDays", "IsActive",
                          "CreatedAtUtc", "IsDeleted"],
                values: [PersonalId, "Personal Loan", "PERSONAL", 0,
                         "Quick personal loan for any purpose — medical, travel, home renovation, and more.",
                         12.00m, 2.00m,
                         10_000m, 500_000m,
                         3, 60,
                         650, 25_000m, 0.50m,
                         18, 65,
                         "Minimum CIBIL score 650. Minimum monthly income ₹25,000. Max DTI ratio 50%.",
                         "[0,1,2,3,4,5]",   // PanCard, Aadhaar, SalarySlip, BankStatement, AddressProof, Photo
                         0.00m, 2.00m,
                         0, true,
                         now, false]);

            // ── BUSINESS LOAN ─────────────────────────────────────────────────
            migrationBuilder.InsertData(
                table: "LoanProducts",
                columns: ["Id", "Name", "Code", "Type",
                          "Description",
                          "InterestRatePerAnnum", "ProcessingFeePercent",
                          "MinAmount", "MaxAmount",
                          "MinTenureMonths", "MaxTenureMonths",
                          "MinCibilScore", "MinMonthlyIncome", "MaxDebtToIncomeRatio",
                          "MinAgeYears", "MaxAgeYears",
                          "EligibilityCriteria", "RequiredDocumentTypes",
                          "PrepaymentPenaltyPercent", "LatePenaltyRatePerAnnum",
                          "GracePeriodDays", "IsActive",
                          "CreatedAtUtc", "IsDeleted"],
                values: [BusinessId, "Business Loan", "BUSINESS", 1,
                         "Collateral-free business loan to fund working capital, equipment, or expansion.",
                         14.00m, 2.50m,
                         50_000m, 2_500_000m,
                         6, 84,
                         700, 50_000m, 0.50m,
                         21, 65,
                         "Minimum CIBIL score 700. Minimum monthly income ₹50,000. Business vintage ≥ 2 years.",
                         "[0,1,3,4,5,7]",   // PanCard, Aadhaar, BankStatement, AddressProof, Photo, ITR
                         1.00m, 2.00m,
                         0, true,
                         now, false]);

            // ── EDUCATION LOAN ────────────────────────────────────────────────
            migrationBuilder.InsertData(
                table: "LoanProducts",
                columns: ["Id", "Name", "Code", "Type",
                          "Description",
                          "InterestRatePerAnnum", "ProcessingFeePercent",
                          "MinAmount", "MaxAmount",
                          "MinTenureMonths", "MaxTenureMonths",
                          "MinCibilScore", "MinMonthlyIncome", "MaxDebtToIncomeRatio",
                          "MinAgeYears", "MaxAgeYears",
                          "EligibilityCriteria", "RequiredDocumentTypes",
                          "PrepaymentPenaltyPercent", "LatePenaltyRatePerAnnum",
                          "GracePeriodDays", "IsActive",
                          "CreatedAtUtc", "IsDeleted"],
                values: [EducationId, "Education Loan", "EDUCATION", 2,
                         "Low-interest education loan for tuition, hostel, and study materials.",
                         10.50m, 1.00m,
                         25_000m, 1_000_000m,
                         6, 120,
                         null, null, null,
                         17, 35,
                         "No minimum CIBIL score. Co-applicant (parent/guardian) required for applicants under 18.",
                         "[0,1,4,5,6]",     // PanCard, Aadhaar, AddressProof, Photo, OfferLetter
                         0.00m, 2.00m,
                         0, true,
                         now, false]);

            // ── EMERGENCY LOAN ────────────────────────────────────────────────
            migrationBuilder.InsertData(
                table: "LoanProducts",
                columns: ["Id", "Name", "Code", "Type",
                          "Description",
                          "InterestRatePerAnnum", "ProcessingFeePercent",
                          "MinAmount", "MaxAmount",
                          "MinTenureMonths", "MaxTenureMonths",
                          "MinCibilScore", "MinMonthlyIncome", "MaxDebtToIncomeRatio",
                          "MinAgeYears", "MaxAgeYears",
                          "EligibilityCriteria", "RequiredDocumentTypes",
                          "PrepaymentPenaltyPercent", "LatePenaltyRatePerAnnum",
                          "GracePeriodDays", "IsActive",
                          "CreatedAtUtc", "IsDeleted"],
                values: [EmergencyId, "Emergency Loan", "EMERGENCY", 3,
                         "Fast-disbursement emergency loan for medical or urgent expenses.",
                         15.00m, 3.00m,
                         5_000m, 100_000m,
                         1, 12,
                         null, null, null,
                         18, 65,
                         "No minimum CIBIL score. Minimal documentation for rapid approval.",
                         "[0,1,5]",         // PanCard, Aadhaar, Photo
                         0.00m, 2.00m,
                         0, true,
                         now, false]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(table: "LoanProducts", keyColumn: "Id", keyValue: PersonalId);
            migrationBuilder.DeleteData(table: "LoanProducts", keyColumn: "Id", keyValue: BusinessId);
            migrationBuilder.DeleteData(table: "LoanProducts", keyColumn: "Id", keyValue: EducationId);
            migrationBuilder.DeleteData(table: "LoanProducts", keyColumn: "Id", keyValue: EmergencyId);
        }
    }
}
