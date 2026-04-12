namespace VelocityCredit.Domain.Enums;

/// <summary>Identifies the type of a KYC or supporting document.</summary>
public enum DocumentType
{
    PanCard = 0,
    Aadhaar = 1,
    SalarySlip = 2,
    BankStatement = 3,
    AddressProof = 4,
    Photo = 5,
    OfferLetter = 6,
    ITR = 7,
    Other = 99,
}
