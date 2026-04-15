namespace VelocityCredit.Domain.Common;

/// <summary>
/// A single data point for dashboard charts.
/// Used to represent labelled metric values in bar, line, and pie charts.
/// </summary>
/// <param name="Label">Display label (e.g., "Jan 2026", "Q1 FY26", "Personal Loan").</param>
/// <param name="Value">Primary metric value.</param>
/// <param name="SecondaryValue">Optional second-axis value (e.g., count vs amount).</param>
public sealed record ChartDataPoint(
    string Label,
    decimal Value,
    decimal? SecondaryValue = null);
