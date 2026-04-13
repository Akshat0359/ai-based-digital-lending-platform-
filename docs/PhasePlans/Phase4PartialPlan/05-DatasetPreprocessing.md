# Phase 4 — India-Specific Dataset Preprocessing

> **Last Updated:** 12 April 2026  
> **Purpose:** Transform US/generic datasets into India-context data for Velocity Credit ML models  
> **Applies To:** Sub-phases 4.1 (Credit Scoring), 4.2 (Loan Recommendations), 4.4 (Financial Insights)

---

## 1. Overview

Some recommended datasets (Lending Club, Home Credit, Give Me Some Credit) are US-based. This document details the complete preprocessing pipeline to make them suitable for an **Indian digital lending context**.

> **Note:** India-native datasets (CreditRiskModelling CIBIL, Indian Banking Transactions) need minimal preprocessing — skip to Section 7 for those.

---

## 2. Currency & Income Scaling

### Approach: PPP-Adjusted Scaling (NOT raw exchange rate)

Using the raw USD→INR exchange rate (~₹83) produces unrealistic income/loan values for the Indian market. Instead, use **Purchasing Power Parity (PPP)** adjusted factor.

```python
# PPP conversion factor (as of 2026)
# India PPP factor ≈ 20-22 (meaning $1 has ~₹20 of purchasing power)
PPP_FACTOR = 20

def convert_usd_to_inr_ppp(usd_amount: float) -> float:
    """Convert USD to INR using PPP-adjusted factor."""
    return usd_amount * PPP_FACTOR
```

### Income Band Mapping

| US Annual Income (USD) | Indian Annual Income (₹) | Indian Monthly Income (₹) | Segment |
|----------------------|--------------------------|--------------------------|---------|
| $15K–$30K | ₹3L–₹6L | ₹25,000–₹50,000 | Lower-middle (salaried) |
| $30K–$60K | ₹6L–₹12L | ₹50,000–₹1,00,000 | Middle class (salaried) |
| $60K–$100K | ₹12L–₹20L | ₹1,00,000–₹1,67,000 | Upper-middle |
| $100K–$200K | ₹20L–₹40L | ₹1,67,000–₹3,33,000 | Self-employed/Business |
| $200K+ | ₹40L+ | ₹3,33,000+ | High net worth |

```python
def convert_annual_income(usd_annual: float) -> dict:
    """Convert US annual income to Indian monthly income."""
    inr_annual = usd_annual * PPP_FACTOR
    inr_monthly = inr_annual / 12
    return {
        'annual_income_inr': round(inr_annual, 0),
        'monthly_income_inr': round(inr_monthly, 0),
        'income_segment': categorize_income(inr_monthly)
    }

def categorize_income(monthly_inr: float) -> str:
    if monthly_inr < 25000: return 'Low'
    if monthly_inr < 50000: return 'Lower-Middle'
    if monthly_inr < 100000: return 'Middle'
    if monthly_inr < 167000: return 'Upper-Middle'
    if monthly_inr < 333000: return 'High'
    return 'Very-High'
```

---

## 3. FICO → CIBIL Score Mapping

### Score Range Conversion

- **FICO range:** 300–850 (US)
- **CIBIL range:** 300–900 (India) — stored in `Borrower.CibilScore` (`Borrower.cs:57`)

```python
def fico_to_cibil(fico_score: int) -> int:
    """
    Linear remapping from FICO (300-850) to CIBIL (300-900).

    FICO 300 → CIBIL 300
    FICO 850 → CIBIL 900
    """
    if fico_score < 300 or fico_score > 850:
        raise ValueError(f"Invalid FICO score: {fico_score}")

    cibil = 300 + ((fico_score - 300) * 600 / 550)
    return round(min(max(cibil, 300), 900))
```

### Band Mapping

| FICO Band | FICO Range | CIBIL Band | CIBIL Range | Risk Level |
|-----------|-----------|------------|-------------|------------|
| Poor | 300–579 | Poor | 300–549 | High risk |
| Fair | 580–669 | Below Average | 550–649 | Medium-high risk |
| Good | 670–739 | Good | 650–749 | Medium risk |
| Very Good | 740–799 | Very Good | 750–849 | Low risk |
| Exceptional | 800–850 | Excellent | 850–900 | Lowest risk |

```python
def fico_band_to_cibil_band(fico: int) -> dict:
    """Map FICO to equivalent CIBIL band with label."""
    cibil = fico_to_cibil(fico)

    if cibil < 550: band = 'Poor'
    elif cibil < 650: band = 'Below Average'
    elif cibil < 750: band = 'Good'
    elif cibil < 850: band = 'Very Good'
    else: band = 'Excellent'

    return {'cibil_score': cibil, 'band': band}
```

---

## 4. Loan Amount Scaling

### Product-Specific Amount Ranges

Aligned with `LoanProduct.cs` entity design (`MinAmount`/`MaxAmount`):

| LoanProductType | Min Amount (₹) | Max Amount (₹) | US Equivalent (USD PPP) |
|----------------|----------------|----------------|------------------------|
| `Personal (0)` | 50,000 | 25,00,000 | $2,500–$125,000 |
| `Business (1)` | 1,00,000 | 50,00,000 | $5,000–$250,000 |
| `Education (2)` | 1,00,000 | 20,00,000 | $5,000–$100,000 |
| `Emergency (3)` | 10,000 | 5,00,000 | $500–$25,000 |

```python
PRODUCT_AMOUNT_RANGES = {
    'Personal':  {'min': 50000,   'max': 2500000},
    'Business':  {'min': 100000,  'max': 5000000},
    'Education': {'min': 100000,  'max': 2000000},
    'Emergency': {'min': 10000,   'max': 500000},
}

def scale_loan_amount(usd_amount: float, product_type: str) -> float:
    """Scale US loan amount to Indian equivalent with product-specific clamping."""
    inr_amount = usd_amount * PPP_FACTOR
    range_info = PRODUCT_AMOUNT_RANGES.get(product_type, PRODUCT_AMOUNT_RANGES['Personal'])
    return round(max(range_info['min'], min(range_info['max'], inr_amount)), 0)
```

---

## 5. Interest Rate Adjustment

### US → India Rate Mapping

- **US rates:** 5–36% (Lending Club)
- **India NBFC rates:** 10–24% for personal loans (typical)

> **Important:** In the Lending Club dataset, `int_rate` is stored as a **string** (e.g., `"13.56%"`). You must strip the `%` and convert to float before any numeric operations:
> ```python
> df['int_rate'] = df['int_rate'].astype(str).str.strip().str.rstrip('%').astype(float)
> ```

```python
def adjust_interest_rate(us_rate: float, product_type: str = 'Personal') -> float:
    """
    Adjust US interest rate to Indian NBFC range.
    Indian NBFCs have higher base cost of capital but lower upper bounds.
    """
    rate_ranges = {
        'Personal':  {'min': 10.0, 'max': 24.0},
        'Business':  {'min': 12.0, 'max': 22.0},
        'Education': {'min':  8.0, 'max': 15.0},
        'Emergency': {'min': 14.0, 'max': 28.0},
    }

    r = rate_ranges.get(product_type, rate_ranges['Personal'])

    # Linear scaling from US range (5-36%) to Indian range
    india_rate = r['min'] + (us_rate - 5.0) / (36.0 - 5.0) * (r['max'] - r['min'])
    return round(max(r['min'], min(r['max'], india_rate)), 2)
```

---

## 6. Employment Type Mapping

### US → VelocityCredit EmploymentType Enum

From `EmploymentType.cs:4-12`:
```csharp
public enum EmploymentType
{
    Salaried = 0,
    SelfEmployed = 1,
    Business = 2,
    Student = 3,
    Retired = 4,
    Unemployed = 5,
}
```

```python
EMPLOYMENT_MAP = {
    # Lending Club emp_title patterns
    'full-time':      0,  # Salaried
    'part-time':      0,  # Salaried
    'employed':       0,  # Salaried
    'self-employed':  1,  # SelfEmployed
    'own business':   2,  # Business
    'entrepreneur':   2,  # Business
    'student':        3,  # Student
    'retired':        4,  # Retired
    'not employed':   5,  # Unemployed
    'unemployed':     5,  # Unemployed

    # Home Credit equivalents
    'Working':           0,
    'Commercial associate': 2,
    'State servant':     0,
    'Pensioner':         4,
    'Student':           3,
    'Businessman':       2,
    'Maternity leave':   0,
    'Unemployed':        5,
}

def map_employment_type(raw_value: str) -> int:
    """Map raw employment string to EmploymentType enum value."""
    raw_lower = raw_value.strip().lower()
    for key, value in EMPLOYMENT_MAP.items():
        if key.lower() in raw_lower or raw_lower in key.lower():
            return value
    return 0  # Default to Salaried
```

---

## 7. Transaction Category Remapping (for Phase 4.4)

### US Merchant → Indian Merchant Category Mapping

```python
MERCHANT_CATEGORY_MAP = {
    # US merchants → Indian equivalents
    'Walmart':        'Grocery',       # DMart, BigBasket
    'Target':         'Grocery',       # Zepto, JioMart
    'Costco':         'Grocery',       # Metro Cash & Carry
    'Amazon':         'Shopping',      # Amazon.in, Flipkart
    'Uber':           'Transport',     # Ola, Rapido
    'Lyft':           'Transport',     # Rapido
    'DoorDash':       'Food_Dining',   # Swiggy
    'Grubhub':        'Food_Dining',   # Zomato
    'Netflix':        'Entertainment', # Netflix, Hotstar
    'Hulu':           'Entertainment', # SonyLIV
    'HBO':            'Entertainment', # Zee5, JioCinema
    'Starbucks':      'Food_Dining',   # Café Coffee Day, Blue Tokai
    'Walgreens':      'Health',        # Apollo Pharmacy, 1mg
    'CVS':            'Health',        # PharmEasy, MedPlus
    'AT&T':           'Utilities',     # Jio, Airtel, Vi
    'Verizon':        'Utilities',     # BSNL
    'Electric Co':    'Utilities',     # BESCOM, MSEDCL
    'Gas Station':    'Transport',     # Indian Oil, Bharat Petroleum
    'Rent':           'Rent',          # Direct NEFT/UPI
}
```

### Payment Channel Enrichment

For Indian context, add realistic payment channel distribution:

```python
import numpy as np

def assign_payment_channel(amount: float, category: str) -> str:
    """Assign realistic Indian payment channel based on amount and category."""
    if amount > 200000:  # >₹2L → RTGS
        return 'RTGS'
    elif amount > 50000:  # ₹50K-₹2L → NEFT
        return np.random.choice(['NEFT', 'IMPS'], p=[0.7, 0.3])
    elif category in ['Rent', 'EMI']:  # Recurring → NEFT/UPI
        return np.random.choice(['NEFT', 'UPI'], p=[0.4, 0.6])
    else:  # Small amounts → mostly UPI
        return np.random.choice(
            ['UPI', 'Card', 'IMPS', 'Cash'],
            p=[0.55, 0.25, 0.10, 0.10]
        )

def generate_upi_description(channel: str, amount: float) -> str:
    """Generate realistic transaction descriptions for Indian payment channels."""
    if channel == 'UPI':
        ref = ''.join([str(np.random.randint(0, 10)) for _ in range(16)])
        vpa = np.random.choice(['@okicici', '@oksbi', '@ybl', '@paytm', '@ibl'])
        return f"UPI/CR/{ref}/user{vpa}"
    elif channel == 'NEFT':
        ifsc = np.random.choice(['HDFC', 'ICIC', 'SBIN', 'UTIB', 'KKBK'])
        return f"NEFT/{ifsc}0{''.join([str(np.random.randint(0,10)) for _ in range(6)])}"
    elif channel == 'IMPS':
        return f"IMPS/{''.join([str(np.random.randint(0,10)) for _ in range(12)])}"
    elif channel == 'RTGS':
        return f"RTGS/{''.join([str(np.random.randint(0,10)) for _ in range(12)])}"
    return f"Card/xxxx-{''.join([str(np.random.randint(0,10)) for _ in range(4)])}"
```

---

## 8. Adding Indian-Specific Synthetic Features

### PAN Number Pattern

From `Borrower.cs:26`: `^[A-Z]{3}[PCHABGJLFT][A-Z][0-9]{4}[A-Z]$`

```python
import random
import string

def generate_pan():
    """Generate a valid-format Indian PAN number."""
    # First 3: random uppercase letters
    first3 = ''.join(random.choices(string.ascii_uppercase, k=3))
    # 4th: entity type (P=Person, C=Company, H=HUF, etc.)
    entity = random.choice('PCHABGJLFT')
    # 5th: random uppercase letter
    fifth = random.choice(string.ascii_uppercase)
    # 4 digits
    digits = ''.join(random.choices(string.digits, k=4))
    # Check letter
    check = random.choice(string.ascii_uppercase)
    return f"{first3}{entity}{fifth}{digits}{check}"
```

### Indian State & City Distribution

```python
# Top lending states with realistic distribution
STATE_DISTRIBUTION = {
    'MH': 0.18,  # Maharashtra
    'DL': 0.12,  # Delhi NCR
    'KA': 0.12,  # Karnataka
    'TN': 0.10,  # Tamil Nadu
    'UP': 0.08,  # Uttar Pradesh
    'GJ': 0.07,  # Gujarat
    'RJ': 0.06,  # Rajasthan
    'WB': 0.05,  # West Bengal
    'TS': 0.05,  # Telangana
    'AP': 0.04,  # Andhra Pradesh
    'KL': 0.04,  # Kerala
    'MP': 0.03,  # Madhya Pradesh
    'PB': 0.03,  # Punjab
    'HR': 0.03,  # Haryana
}

CITY_TIERS = {
    'Tier1': ['Mumbai', 'Bengaluru', 'Delhi', 'Hyderabad', 'Chennai', 'Kolkata'],
    'Tier2': ['Pune', 'Ahmedabad', 'Jaipur', 'Lucknow', 'Kochi', 'Chandigarh', 'Indore'],
    'Tier3': ['Nagpur', 'Coimbatore', 'Vadodara', 'Bhopal', 'Visakhapatnam', 'Mysuru'],
}
```

### PIN Code Format

From `Borrower.cs:46`: `^[1-9][0-9]{5}$`

```python
# State-to-PIN-prefix mapping (first 2 digits)
STATE_PIN_PREFIX = {
    'MH': ['40', '41', '42', '43', '44'],
    'DL': ['11'],
    'KA': ['56', '57', '58', '59'],
    'TN': ['60', '61', '62', '63', '64'],
    'UP': ['20', '21', '22', '23', '24', '25', '26', '27', '28'],
    'GJ': ['36', '37', '38', '39'],
}

def generate_pincode(state: str) -> str:
    """Generate valid-format Indian PIN code for a state."""
    prefixes = STATE_PIN_PREFIX.get(state, ['11'])
    prefix = random.choice(prefixes)
    suffix = ''.join(random.choices(string.digits, k=4))
    return f"{prefix}{suffix}"
```

---

## 9. Complete Preprocessing Pipeline

### Helper Functions

The complete pipeline below relies on several helper functions. They are defined here for reference:

```python
# ── Helper: Map Lending Club purpose to product type string ──
def map_purpose(purpose: str) -> str:
    """Map Lending Club purpose to VelocityCredit product type name for amount clamping."""
    purpose_to_product = {
        'debt_consolidation': 'Personal',
        'credit_card': 'Personal',
        'home_improvement': 'Personal',
        'major_purchase': 'Personal',
        'car': 'Personal',
        'vacation': 'Personal',
        'wedding': 'Personal',
        'moving': 'Personal',
        'other': 'Personal',
        'small_business': 'Business',
        'renewable_energy': 'Business',
        'educational': 'Education',
        'medical': 'Emergency',
    }
    return purpose_to_product.get(str(purpose).lower().strip(), 'Personal')


# ── Helper: Map Lending Club grade to CIBIL score ──
def grade_to_cibil(grade: str) -> int:
    """
    Map Lending Club letter grade (A-G) to approximate CIBIL score.
    Used as fallback when fico_range_low is not available.
    """
    grade_cibil_map = {
        'A': 830,  # Excellent
        'B': 770,  # Very Good
        'C': 710,  # Good
        'D': 650,  # Below Average
        'E': 590,  # Poor
        'F': 500,  # Very Poor
        'G': 400,  # Extremely Poor
    }
    return grade_cibil_map.get(str(grade).upper().strip(), 650)


# ── Helper: Map Lending Club purpose to LoanProductType enum value ──
def map_purpose_to_enum(purpose: str) -> int:
    """Map Lending Club purpose to LoanProductType enum integer value."""
    purpose_enum_map = {
        'debt_consolidation': 0,  # Personal
        'credit_card': 0,
        'home_improvement': 0,
        'major_purchase': 0,
        'car': 0,
        'vacation': 0,
        'wedding': 0,
        'moving': 0,
        'other': 0,
        'small_business': 1,      # Business
        'renewable_energy': 1,
        'educational': 2,          # Education
        'medical': 3,              # Emergency
    }
    return purpose_enum_map.get(str(purpose).lower().strip(), 0)
```

### Pipeline Function

```python
def preprocess_lending_club_for_india(df: pd.DataFrame) -> pd.DataFrame:
    """
    Complete pipeline to transform Lending Club data for Indian context.
    """
    result = df.copy()

    # 0. Parse string-formatted columns (Lending Club stores int_rate as "13.56%")
    if 'int_rate' in result.columns and result['int_rate'].dtype == object:
        result['int_rate'] = (
            result['int_rate'].astype(str).str.strip().str.rstrip('%')
            .replace('', np.nan).astype(float)
        )

    # 1. Currency scaling
    result['monthly_income_inr'] = result['annual_inc'].apply(
        lambda x: convert_annual_income(x)['monthly_income_inr']
    )

    # 2. Loan amount scaling
    result['loan_amount_inr'] = result.apply(
        lambda row: scale_loan_amount(row['loan_amnt'], map_purpose(row['purpose'])),
        axis=1
    )

    # 3. FICO → CIBIL
    if 'fico_range_low' in result.columns:
        result['cibil_score'] = result['fico_range_low'].apply(fico_to_cibil)
    elif 'grade' in result.columns:
        result['cibil_score'] = result['grade'].apply(grade_to_cibil)

    # 4. Interest rate adjustment
    result['interest_rate_india'] = result.apply(
        lambda row: adjust_interest_rate(row['int_rate'], map_purpose(row['purpose'])),
        axis=1
    )

    # 5. Employment type
    if 'emp_title' in result.columns:
        result['employment_type'] = result['emp_title'].fillna('employed').apply(map_employment_type)

    # 6. Product type mapping
    result['product_type'] = result['purpose'].apply(map_purpose_to_enum)

    # 7. Add Indian-specific features
    result['pan_number'] = [generate_pan() for _ in range(len(result))]
    result['state'] = np.random.choice(
        list(STATE_DISTRIBUTION.keys()),
        size=len(result),
        p=list(STATE_DISTRIBUTION.values())
    )
    result['pincode'] = result['state'].apply(generate_pincode)

    # 8. DTI recalculation
    result['dti_ratio'] = result['installment'] * PPP_FACTOR / result['monthly_income_inr']
    result['dti_ratio'] = result['dti_ratio'].clip(0, 1)

    return result
```

---

## 10. Datasets Requiring NO India Preprocessing

| Dataset | Why No Preprocessing Needed |
|---------|---------------------------|
| **CreditRiskModelling CIBIL** | Already India-native with CIBIL scores |
| **Loan Approval (Jayapriya)** | Already in Indian context (CIBIL, INR) |
| **Indian Banking Transactions 2019–2024** | Already has UPI/NEFT channels, Indian states (reference data — no longer primary for 4.4a/4.4b) |

For these datasets, only minor cleanup is needed:
- Handle missing values
- Normalize column names to match entity field names
- Validate CIBIL scores are in 300–900 range
- Ensure amounts are in INR

> **Note:** Phase 4.4a (Anomaly Detection) now uses **IEEE-CIS Fraud Detection** and Phase 4.4b (Financial Health) now uses **Give Me Some Credit**. Both are US-based datasets that need India-context preprocessing (see Sections 2–9). The Indian Banking Transactions dataset remains available for supplementary analysis.
