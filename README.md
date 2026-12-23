# 🎯 InsightHub — Career Guidance Platform
 
> **Graduation Project** | ASP.NET Core 10 · Entity Framework Core · SQL Server
 
InsightHub bridges the gap between computer science graduates and the real job market by combining psychometric assessment with empirical data from employed professionals — replacing abstract career advice with measurable, data-driven recommendations.
 
---
 
## 📌 Table of Contents
 
- [Overview](#overview)
- [Features](#features)
- [System Architecture](#system-architecture)
- [How It Works](#how-it-works)
- [Algorithm Details](#algorithm-details)
- [API Reference](#api-reference)
- [Data Models](#data-models)
- [Career Tracks](#career-tracks)
- [Tech Stack](#tech-stack)
- [Getting Started](#getting-started)
- [Testing](#testing)
---
 
## Overview
 
InsightHub targets **unemployed CS graduates and students** who struggle to choose a career path. Instead of generic personality tests, the platform:
 
1. Compares interests, choices and work style across 9 tech tracks using 45 questions
2. Recommends up to three tracks, with **reasons taken from the person's own answers**
3. Shows survey data from **employed professionals** next to each track, for information
---
 
## Features
 
| Feature | Description |
|---|---|
| 🧠 Career Quiz | 45 questions about interests, situations and work style, across 9 tech tracks |
| 💬 Explained Results | Reasons, a point to watch, and how clear the result is |
| 👥 Professional Persona | Behavioral benchmarks from real employees (teamwork, resilience, etc.) |
| 🏷️ Category Labels | Tracks grouped by industry category (IT, Creative, Engineering, Scientific) |
| 🔐 JWT Auth | Secure endpoints with role-aware question delivery |
| ♻️ Upsert Logic | Re-submissions update existing answers, no duplicates |
 
---
 
## System Architecture
 
```
┌─────────────────┐
│   Client App    │
│  (React/Mobile) │
└────────┬────────┘
         │ HTTP/JSON
         ▼
┌─────────────────────────────────────┐
│   ASP.NET Core Web API              │
│  ┌──────────────────────────────┐   │
│  │  CareerQuizController        │   │
│  │  - GET  /questions           │   │
│  │  - POST /full-match          │   │
│  └──────────┬───────────────────┘   │
│             ▼                       │
│  ┌──────────────────────────────┐   │
│  │  CareerQuizService           │   │
│  │  - GetQuestionsAsync()       │   │
│  │  - GetMatchResultAsync()     │   │
│  │  - GetStoredResultAsync()    │   │
│  └──────────┬───────────────────┘   │
│             ▼                       │
│  ┌──────────────────────────────┐   │
│  │  Entity Framework Core       │   │
│  └──────────┬───────────────────┘   │
└─────────────┼───────────────────────┘
              ▼
    ┌──────────────────┐
    │   SQL Server     │
    └──────────────────┘
```
 
---
 
## How It Works

### User Journey

```
A person who is not employed registers
       ↓
Answers 45 questions (Q201-245)
       ↓
CareerQuizScorer ranks the 9 tracks
       ↓
Results returned
  ├── Up to 3 tracks, each with reasons and a point to watch
  ├── How clear the result is (Clear, Moderate or Close)
  └── Market insights (averages from employed users, for information only)
```

### Question Breakdown

| ID Range | Audience | Purpose |
|---|---|---|
| 101–120 | Employed | Survey about work and behavior |
| 201–227 | Not employed | Interests: 3 activities per track, from "Strongly dislike" to "Strongly like" |
| 228–233 | Not employed | Situations: a choice between the activities of three tracks |
| 234–245 | Not employed | Work style: a statement and its opposite for each of six traits |

Questions 121–160 belonged to the old quiz. They stay in existing databases because stored answers refer to them, but they are no longer asked.

---

## Algorithm Details

`CareerQuizCatalog` holds the questions and what they mean. `CareerQuizScorer` ranks the tracks:

| Part | Weight | How it is scored |
|---|---|---|
| Interests | 60% | The average of a track compared with the person's own average |
| Situations | 25% | How often the track was chosen. Every track appears twice |
| Work style | 15% | How close the traits are to what the track needs. Opposite statements cancel out answers of someone who agrees with everything |

- A track is left out when its activities were disliked, or when they were neither liked nor above the person's average. `topTracks` can therefore have fewer than three tracks, or none.
- The questions, the weights and the traits of each track are a first estimate. They have not been tested on real people. This is career guidance, not a psychological test.

### Market Data

Market data comes from employed users who answered the survey (`POST /api/Survey/submit`). It is shown with a track, but **does not change the order**.

- At least 5 employees of the track must have answered (`MarketStatistics.MinimumRespondents`). Below that, `totalEmployeesInTrack` is 0 and the other values are empty.
- **Invented data (Development only):** `DummyDataSeeder` creates 2,000 employed users with random answers. It runs only when the environment is `Development` **and** `Seeding:MarketData` is `true` (off by default). Never point it at a database real users see.

---

## API Reference

All endpoints below need a JWT, also `POST /api/News` and `POST /api/JobsOffers`. `InsightHub.API/InsightHub.http` has an example of the most used requests. Every error has a `message` that can be shown to the user.

### `GET /api/CareerQuiz/questions`

Returns the 45 questions in the order to show them.

```json
[
  {
    "id": 201,
    "text": "...",
    "type": "Choice",
    "options": [
      { "id": 1, "text": "Strongly dislike", "numericValue": 1 },
      { "id": 5, "text": "Strongly like", "numericValue": 5 }
    ]
  }
]
```

### `POST /api/CareerQuiz/full-match`

Needs every question from 201 to 245 exactly once. `answerValue` is the `numericValue` of the chosen option.

```json
{
  "answers": [
    { "questionId": 201, "answerValue": 4 },
    { "questionId": 202, "answerValue": 2 }
  ]
}
```

The response, shortened:

```json
{
  "message": "...",
  "clarity": "Clear",
  "topTracks": [
    {
      "track": { "trackId": 2, "trackName": "Backend Dev", "score": 14, "maxScore": 15 },
      "combinedScore": 82.5,
      "trackSimilarityScore": 78.0,
      "similarityMessage": "...",
      "reasons": ["..."],
      "watchOut": "",
      "marketInsights": { "totalEmployeesInTrack": 24, "avgTechnicalLevel": 4.2 }
    }
  ]
}
```

- `combinedScore` decides the order.
- `track.score` is the interest points out of 15.
- `trackSimilarityScore` is how well the work style fits, 0 to 100.
- `similarityMessage` is the reasons as one text, for older app versions.

### `GET /api/CareerQuiz/result`

Returns the stored result in the same form. `clarity` and `reasons` are empty for results of the old quiz.

---

## Data Models
 
### Core Entities
 
```csharp
ApplicationUser   // ASP.NET Identity + IsEmployed + TrackId
Question          // Id, Text, Type, AppliesTo, MaxValue, TrackId, IsCareerQuiz
SurveyResponse    // UserId, QuestionId, AnswerValue
Track             // Id, Name, Description, RequiredSkills
CategoryLabel     // Id, Name → many-to-many with Track
QuestionOption    // QuestionId, Text, NumericValue (for MultiChoice questions)
```
 
### Question Types
 
| Enum Value | Usage |
|---|---|
| `Scale` | Slider 1–N (configurable MaxValue) |
| `YesNo` | Binary 0 or 1 |
| `MultiChoice` | Predefined options with NumericValue |
 
---
 
## Career Tracks
 
| ID | Track | Category |
|---|---|---|
| 2 | Backend Dev | IT Jobs |
| 3 | Frontend Dev | IT Jobs · Creative & Design |
| 4 | Mobile Dev | IT Jobs |
| 5 | Game Dev | IT Jobs · Creative & Design |
| 6 | Cybersecurity | IT Jobs |
| 7 | Embedded | IT Jobs · Engineering |
| 8 | AI/ML | IT Jobs · Scientific & QA |
| 9 | QA/Testing | IT Jobs · Scientific & QA |
| 10 | Data Analysis | IT Jobs · Scientific & QA |
 
---
 
## Tech Stack
 
| Layer | Technology |
|---|---|
| Language | C# (.NET 10) |
| Framework | ASP.NET Core Web API |
| ORM | Entity Framework Core (Code-First) |
| Database | SQL Server |
| Auth | ASP.NET Identity + JWT Bearer |
| Architecture | Controller → Service → Repository pattern |
 
---
 
## Getting Started
 
### Prerequisites
 
- .NET 10 SDK
- SQL Server (local or Docker)
### Setup

Run these commands in PowerShell.

```powershell
git clone https://github.com/InsightHubapp/Back-End-Department.git
cd Back-End-Department

# Your own settings. Git ignores appsettings.json.
Copy-Item InsightHub.API/appsettings.Example.json InsightHub.API/appsettings.json

# Your own signing key. The API refuses to start with the placeholder.
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($b)) --project InsightHub.API

# The mailbox that sends the codes. Without it nobody can register or reset a password.
# For Gmail, use an app password.
dotnet user-secrets set "VerifierEmail:Email" "you@example.com" --project InsightHub.API
dotnet user-secrets set "VerifierEmail:AppPassword" "your-app-password" --project InsightHub.API

# Creates or updates the database. If "dotnet ef" is missing: dotnet tool install --global dotnet-ef
dotnet ef database update --project InsightHub.Infrastructure --startup-project InsightHub.API

# Run the project. Tracks and questions are added on startup.
dotnet run --project InsightHub.API
```

- Change `ConnectionStrings:DefaultConnection` in `appsettings.json` if your SQL Server is not `localhost`.
- If you already have an `appsettings.json`, keep it. A `Jwt:Key` stored with `dotnet user-secrets` wins over the one in the file, but only in Development.
- On a server, environment variables can replace the file. The API needs at least `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `VerifierEmail__Email` and `VerifierEmail__AppPassword`.
- **Back up a database that holds real data before you update it.** `UniqueResultsAndSyncIndexes` removes duplicate rows, which cannot be undone. Update the database before you start a new version of the API.
- Web pages may call the API only when their address is in `Cors:AllowedOrigins`. The mobile app does not need it.
- Set `Seeding:MarketData` to `true` only for a local database, if you want invented market data.

---

## Testing
 
```powershell
dotnet test
```

The tests run the real API on a new SQL Server database, which is deleted at the end. They use LocalDB. Set `INSIGHTHUB_TEST_SQL` to a connection string to use another server. No mail is sent and no external service is called.

### Performance Targets
 
| Endpoint | Target |
|---|---|
| `GET /questions` | < 200ms |
| `POST /full-match` | < 2000ms |
| DB queries per match | ≤ 5 |
 
---
 
## Version History
 
| Version | Highlights |
|---|---|
| 1.0 | Boolean-flag filtering, lenient validation, static score mapping |
| 2.0 | ID-range filtering (deterministic), strict 50-question contract, payload-driven scoring, 93% error reduction |
| 3.0 | New 45-question career quiz with reasons, safer accounts and settings, API tests |
 
---
 
> **Graduation Project** — InsightHub Development Team · 2025
 
