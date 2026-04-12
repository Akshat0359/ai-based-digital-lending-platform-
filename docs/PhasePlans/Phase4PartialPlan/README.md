# Phase 4: AI Features — Research & Implementation Plan

> **Last Updated:** 12 April 2026  
> **Platform:** Velocity Credit — India-based Digital Lending (.NET 10 Clean Architecture)  
> **Repository:** `chethandvg/velocity_credit`

## Overview

Phase 4 introduces AI-powered features across four sub-phases:

| Sub-Phase | Feature | Model Type | Deployment |
|-----------|---------|-----------|------------|
| **4.1** | Credit Scoring | LightGBM → ONNX | ONNX Runtime in .NET 10 |
| **4.2** | Loan Recommendations | XGBoost → ONNX | ONNX Runtime in .NET 10 |
| **4.3** | AI Chatbot | GPT-5.4-nano via Semantic Kernel | OpenAI API |
| **4.4** | Financial Insights | Isolation Forest + Random Forest → ONNX | ONNX Runtime in .NET 10 |

## Document Index

| # | Document | Description |
|---|----------|-------------|
| 01 | [Credit Scoring](./01-CreditScoring.md) | Dataset selection, model architecture, .NET integration for default prediction |
| 02 | [Loan Recommendations](./02-LoanRecommendations.md) | Multi-class product recommendation using borrower profiles |
| 03 | [AI Chatbot](./03-AIChatbot.md) | Semantic Kernel + GPT-5.4-nano integration, function calling, RAG FAQ |
| 04 | [Financial Insights](./04-FinancialInsights.md) | Anomaly detection + financial health classification |
| 05 | [Dataset Preprocessing](./05-DatasetPreprocessing.md) | India-specific data transformations (currency, CIBIL, income, merchants) |
| 06 | [Model Training](./06-ModelTraining.md) | Model architecture comparison, ONNX export, benchmarks |
| 07 | [.NET Integration](./07-DotNetIntegration.md) | Clean Architecture placement, DI patterns, code patterns |
| 08 | [Colab Notebooks](./notebooks/) | Google Colab notebook outlines for each sub-phase |

## Technology Stack (Verified 12 April 2026)

| Technology | Version | Status |
|-----------|---------|--------|
| .NET | 10.0.5 | ✅ Production (project uses `net10.0`) |
| Microsoft.ML.OnnxRuntime | 1.24.4 | ✅ Latest stable, .NET 10 compatible |
| Microsoft.SemanticKernel | 1.74.0 | ✅ Latest stable, .NET 10 compatible |
| OpenAI GPT-5.4-nano | GA | ✅ $0.20/1M input, $1.25/1M output |
| onnxmltools (Python) | 1.16.0 | ✅ LightGBM + XGBoost export supported |
| LightGBM (Python) | Latest | ✅ ONNX export via onnxmltools |
| XGBoost (Python) | Latest | ✅ ONNX export via onnxmltools |

## Quick Start

1. Read the documents in order (01 → 07) for a comprehensive understanding
2. Use the Colab notebook outlines in `notebooks/` for model training
3. Follow `07-DotNetIntegration.md` for integrating trained models into the codebase
4. The existing `LoanApplication.CreditAssessmentId` (Phase 4 placeholder, line 54 of `LoanApplication.cs`) is the entry point for 4.1

## Existing Codebase Integration Points

```
src/VelocityCredit.Domain/Entities/Lending/
├── Borrower.cs         ← AI feature input (CIBIL, income, employment)
├── LoanProduct.cs      ← Product eligibility + recommendation target
├── LoanApplication.cs  ← CreditAssessmentId placeholder (line 54)
└── Loan.cs             ← Post-disbursement tracking

src/VelocityCredit.Application/Abstractions/
├── IUnitOfWork.cs      ← Add Phase 4 repositories here
└── AI/                 ← NEW: AI service interfaces

src/VelocityCredit.Infrastructure/
├── DependencyInjection.cs  ← Add AddAiServices() method
├── AI/                     ← NEW: ONNX + Semantic Kernel implementations
│   ├── Models/             ← ONNX model files
│   ├── CreditScoringService.cs
│   ├── LoanRecommendationService.cs
│   ├── AnomalyDetectionService.cs
│   └── ChatbotService.cs
```
