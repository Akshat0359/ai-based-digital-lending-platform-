namespace VelocityCredit.Api.Authorization;

/// <summary>
/// Contains constants for authorization policy names.
/// Use these constants instead of magic strings for type safety.
/// </summary>
public static class PolicyNames
{
    // Email & MFA policies
    public const string EmailVerified = "EmailVerified";
    public const string TwoFactorEnabled = "TwoFactorEnabled";

    // Role-based policies
    public const string RequireUserRole = "RequireUserRole";
    public const string RequireManagerRole = "RequireManagerRole";
    public const string RequireAdminRole = "RequireAdminRole";
    public const string RequireSuperAdminRole = "RequireSuperAdminRole";

    // Resource ownership policy
    public const string ResourceOwner = "ResourceOwner";

    // Product policies
    public static class Products
    {
        public const string View = "Products.View";
        public const string Create = "Products.Create";
        public const string Update = "Products.Update";
        public const string Delete = "Products.Delete";
    }

    // Borrower policies
    public static class Borrower
    {
        /// <summary>Authenticated user managing their own borrower profile.</summary>
        public const string ManageOwn = "Borrower.ManageOwn";
    }

    // Loan application policies
    public static class LoanApplications
    {
        /// <summary>Authenticated user managing their own loan applications.</summary>
        public const string ManageOwn = "LoanApplications.ManageOwn";
    }

    // Loan policies
    public static class Loans
    {
        /// <summary>Authenticated user viewing their own loans.</summary>
        public const string ViewOwn = "Loans.ViewOwn";
    }

    // Document policies
    public static class Documents
    {
        /// <summary>Authenticated user managing their own documents.</summary>
        public const string ManageOwn = "Documents.ManageOwn";
    }

    // Payment policies
    public static class Payments
    {
        /// <summary>Authenticated user managing their own payments.</summary>
        public const string ManageOwn = "Payments.ManageOwn";
    }

    // Analytics policies
    public static class Analytics
    {
        /// <summary>Authenticated user viewing their own analytics.</summary>
        public const string ManageOwn = "Analytics.ManageOwn";
    }

    // Notification policies
    public static class Notifications
    {
        /// <summary>Authenticated user viewing their own notifications.</summary>
        public const string ViewOwn = "Notifications.ViewOwn";
    }

    // AI policies
    public static class AI
    {
        /// <summary>Authenticated user accessing AI credit scoring.</summary>
        public const string CreditScore = "AI.CreditScore";

        /// <summary>Authenticated user accessing AI recommendations.</summary>
        public const string Recommendations = "AI.Recommendations";

        /// <summary>Authenticated user accessing AI chatbot.</summary>
        public const string Chatbot = "AI.Chatbot";

        /// <summary>Authenticated user viewing anomaly alerts.</summary>
        public const string Anomalies = "AI.Anomalies";

        /// <summary>Authenticated user viewing financial health.</summary>
        public const string FinancialHealth = "AI.FinancialHealth";
    }
}

