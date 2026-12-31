# Loan and credit services

Four small .NET 11 services that manage customers, loans, payments, court cases and credit grades for banks and a credit bureau.

## Preface: how I built this, and where AI fits

I'm a senior full-stack TypeScript engineer, and this is the first time in my career that I've used .NET. I started learning it a few days ago with a Socratic tutor web app, then used Claude Code to close the gap in C# syntax and framework details. The brief asks for a clear statement on AI use, so here it is.

[![The .NET tutor: I cite a line about array.filter from the lesson, and Claude answers with a hint and a question](docs/dotnet-tutor.png)](docs/dotnet-tutor.md)

*I cite a line I don't understand, and Claude explains it from a TypeScript perspective, so it helps me understand. Then it asks me a question back. **[▶ Watch the 20-second walkthrough](docs/dotnet-tutor.md)**.*

A month of C# practice doesn't fit into a few days, but this is how I've been working on it.

**I directed the design and the business logic. Claude Code wrote most of the implementation, but I reviewed it, approved it and took it through several rounds of iteration.** I worked through the gaps in the brief, challenged what Claude proposed, and made the final call on the business rules, the assumptions and the design. Claude also helped me with the project scaffolding, the Docker setup, the scripts and making the documentation readable. The responsibility is mine, and I can explain any line of code or documentation in this repository.

**To see where my most important contributions are, read [Assumptions](#assumptions), [Architecture](#architecture), [Design decisions](#design-decisions) and [Beyond the brief](#beyond-the-brief).**

## Contents

1. [Quick start](#quick-start)
2. [Try the API](#try-the-api)
3. [Architecture](#architecture)
4. [Assumptions](#assumptions)
5. [Design decisions](#design-decisions)
6. [Beyond the brief](#beyond-the-brief)
7. [Credit grade](#credit-grade)
8. [Security](#security)
9. [Project layout](#project-layout)

## Quick start

You need Docker Compose v2 and free ports 8081 to 8084.

| Task | Command |
|---|---|
| Run the project (the first run also adds the demo data) | `docker compose up --build --wait` |
| Run all tests | `docker compose --profile test run --build --rm tests` |
| Stop | `docker compose down` |

**Dependencies:** .NET 11, PostgreSQL 17, EF Core with Npgsql, JWT Bearer, Swagger UI and xUnit. Docker downloads all of them. The package versions are in [Directory.Packages.props](Directory.Packages.props).

| Service | Swagger UI | OpenAPI file |
|---|---|---|
| Identity | http://localhost:8081/swagger | [identity.json](docs/openapi/identity.json) |
| Customer | http://localhost:8082/swagger | [customer.json](docs/openapi/customer.json) |
| Loan | http://localhost:8083/swagger | [loan.json](docs/openapi/loan.json) |
| Scoring | http://localhost:8084/swagger | [scoring.json](docs/openapi/scoring.json) |

## Try the API

There are two ways:

1. **Bruno (easiest):** install [Bruno](https://www.usebruno.com) and open the [bruno](bruno) folder as a collection. Run `1 Log in` first, then any other request. It logs you in as a bank and as the credit bureau, and every request is already filled in.
2. **OpenAPI:** import the files from [docs/openapi](docs/openapi) into Postman or any other API client. Set the base URL of each service from the table in [Quick start](#quick-start), and log in with one of the test users.

**Test users:** `bank.officer` with password `Bank#Demo2026` (bank user), and `bureau.admin` with password `Bureau#Demo2026` (credit bureau user).

## Architecture

```mermaid
flowchart TB
  user["Bank user or credit bureau user"]

  subgraph compose["Docker Compose network"]
    identity["identity-service :8081<br/>users, roles, tokens"]
    customer["customer-service :8082<br/>customers, loan eligibility"]
    loan["loan-service :8083<br/>loans, payments, litigation"]
    scoring["scoring-service :8084<br/>credit grades and history, timed job"]

    subgraph postgres["PostgreSQL: one database and one login per service"]
      identityDb[("identity")]
      customerDb[("customer")]
      loanDb[("loan")]
      scoringDb[("scoring")]
    end
  end

  user -->|"username and password"| identity
  user -->|"Bearer token"| customer
  user -->|"Bearer token"| loan
  user -->|"Bearer token"| scoring

  loan -->|"may this customer get a loan?<br/>customer names"| customer
  loan -->|"institution names"| identity
  scoring -->|"customer ids, block on grade F"| customer
  scoring -->|"credit facts"| loan

  identity --- identityDb
  customer --- customerDb
  loan --- loanDb
  scoring --- scoringDb
```

Not drawn: every service reads the public signing key from the identity service, and the loan and scoring services get their own token there.

**Database:** the tables are in [docs/database.png](docs/database.png). Each service applies the EF Core migrations in `src/<Name>.Api/Migrations` to its own database when it starts.

| Service | Owns | Why it is separate |
|---|---|---|
| identity | Institutions, users, signing key | Only one service issues tokens |
| customer | Customers, loan eligibility | All institutions share the same customers |
| loan | Loans, payments, litigation | A payment and its loan change in one transaction |
| scoring | Credit grades and their history | It covers all banks and can be slow without slowing the others |

## Assumptions

### Terms

- "Customer CID" means the Civil ID.
- "Tenor" is the length of the loan in months.
- An "active" loan is a loan with the status Open.
- "Load ID" means Loan ID.

### Loans and payments

- Loan due dates are equal installments across N months. The first is one month after the start date.
- The rate is a yearly percentage, and interest is charged on the remaining balance.
- A payment covers the oldest unpaid installment first. The next due payment is that installment, across all open loans.
- A loan closes when it is fully paid.
- A delinquent loan is a loan that is not paid over 30 days (aka a month). Each installment that late counts as one delinquency, and it still counts in the grade after a late payment.
- The active loan total adds the original amounts of open loans with no pending court case.
- The same payment uploaded twice counts twice, because the brief gives payments no identifier.

### Users and customers

- A bank user uploads payments for the loans of their own bank. A credit bureau user can upload payments for the loans of every bank. The brief does not say who uploads them.
- A bank can list all customers who have taken a loan from it, open or closed, and get their credit grades. One person can be a customer of several banks.
- A bank can also look up any other customer by Civil ID and get the credit grade, because it needs both to decide on a first loan. See the note on customer consent below.
- An institution is a bank or the credit bureau. Every user belongs to one, and the user's role decides what they can do.
- A customer with a credit grade of F is blocked automatically from new loans at every bank. This is my guess at the business rule, because the brief does not connect the grade to the loan eligibility.
- The credit bureau can also block a customer by its own decision. Existing loans continue in both cases.
- Only the credit bureau removes a block, also after the grade improves. **This is not complete yet:** see the [open question](#open-question-removing-a-customers-loan-block).
- Each user has a `customerAccess` of either `Read` or `ReadWrite`.

> [!IMPORTANT]
> **While the grade is still F, a removed block comes back.** Unblocking is not a complete feature yet, because it needs business rules from the credit bureau. See [Open question: removing a customer's loan block](#open-question-removing-a-customers-loan-block).

> [!NOTE]
> **Customer consent:** this is a sample app, so a bank can look up a customer without asking them. In production, this is a matter of customer privacy.
>
> - **What I would build:** an integration with the Kuwait Mobile ID app, so the customer approves each request before the bank sees any data. Every request would be saved with the bank, the user, the customer, the purpose, the time and the customer's answer.
> - **The rules:** Kuwait's credit information law ([Law No. 9 of 2019](https://www.cbk.gov.kw/en/images/law-9-2019-credit-info-158102_v20_tcm10-158102.pdf)) requires the customer's authorization, and CITRA has a data privacy regulation.

### Litigation

- A litigation's status is always `Pending` on creation.
- The first verdict on a court case is final. A second one is refused.

### Grades

- A saved grade can be about a minute old, because a timed job calculates the grades. Saved grades can be queried, for example to find every customer with an F.
- An older calculation never replaces a newer grade.
- I chose to save grades because we want their history. Each change of a customer's grade is kept, so the credit bureau can see how it moves over time, for fraud checks or historical analysis.

### Platform

- I chose .NET 11, the newest stable release.

### Open question: removing a customer's loan block

I find this the trickiest business logic in the whole assignment. The brief asks to block a customer from receiving a loan, but it doesn't say how to remove the block. Without the credit bureau's business rules, I can't know what unblocking should mean or when it is allowed. So I kept the rule simple: an F always means blocked.

- **Why it matters:** while a customer is blocked, no bank can give them a new loan. Unblocking is the only way for banks to lend to them again.
- **The problem today:** if the bureau unblocks a customer whose grade is still F, the timed job blocks them again within about 60 seconds. That defeats the purpose of unblocking.
- **What it needs:** the credit bureau has to decide when a block can be removed, and for how long. An unblock should not last forever, because then the grade would mean nothing. But a customer should get a chance to recover, so banks can lend to them in the future.

## Design decisions

The comments that start with `Decision:` in the code show the decisions I took that drive the shape, direction and structure of the codebase. Each one sits next to the code it affects. To list them all, run `git grep "Decision:"`. The list below covers the main design decisions:

- **Business rules live in the tests:** I wanted the business logic written down as tests, so a change that breaks a rule fails a test. The grade, installment and Civil ID rules are in [tests/Unit](tests/Unit), and the rules across services, such as a grade of F blocking new loans, are in [FunctionTests.cs](tests/EndToEnd/FunctionTests.cs).
- **Money:** all money is stored as whole fils in `bigint` columns, so amounts stay exact. This works because there is only one currency.
- **Enums:** columns with fixed values are PostgreSQL enums, so the database refuses any other value. The API answers 400 to an unknown one.
- **Bank names:** a loan, a payment and a court case store only the id of the bank. The name is stored once, in the identity service, so a bank that changes its name is updated in one place.
- **Civil ID:** it needs 12 digits, a real birth date and a correct check digit, or the API answers 400 ([CivilId.cs](src/Customer.Api/CivilId.cs)). A unique index allows one customer per Civil ID, so a second one gets a 409.
- **Birth date:** `dateOfBirth` must match the date inside the Civil ID, on create and on update. Otherwise the API answers 400, so a customer never has two different birth dates.
- **Customers of a bank:** all banks share the same customer records, and only a loan connects a customer to a bank. That is why the loan service has this list (`GET /api/v1/customers`). It asks the customer service for the names, so they are stored once.
- **Any customer, but not every loan:** a bank finds any customer by Civil ID or id, and the grade covers the loans of all banks. The loans behind the grade stay hidden, so a bank learns the risk but not which other bank gave a loan.
- **Pages:** the list returns up to 200 customers at a time. The next page starts after the last customer id, so a new customer never shifts the pages.
- **Audit columns:** every table has `created_at`, `edited_at`, `deleted_at`, `created_by` and `edited_by`. A delete only marks the row.
- **Payment uploads use a transaction and locks:** each upload is one database transaction that first locks its loans (`SELECT ... FOR UPDATE`). A second upload for the same loan waits, so two uploads at the same moment cannot overpay it.
- **Partial uploads:** a row that does not fit its loan, for example a payment above the outstanding amount, is rejected with a reason. The other rows are saved together. An unexpected error saves nothing.
- **Court verdicts use the same lock:** two verdicts at the same moment cannot overwrite each other. The first one is saved, and the second gets a 409.
- **Timed grading:** a job grades every customer every 60 seconds, so reading a grade is fast. A saved grade can be about a minute old, or older if a run fails.
- **Fresh grades:** `calculated_at` records when the calculation started. An older calculation never replaces a newer one, and every response shows the time as `calculatedAt`.
- **Two tables for grades:**
  - **`credit_scores` is the grade now.** It has one row per customer, updated on every run, so it also shows when the grade was last checked.
  - **`credit_score_history` is how the grade changed.** It gets a new row only when the grade changes, so it doesn't repeat the same grade every minute. Only the credit bureau can read it.
  - **They always agree.** Both are saved in one transaction that locks the customer's row, so a change is never recorded twice.
- **Rounding:** each installment is rounded down to whole fils, and the last one takes the difference.
- **Outages:** no loan is created when the customer service does not answer, because the block cannot be checked.

## Beyond the brief

The brief does not ask for these. I added them because a real system needs them, or because they make the project easier to review.

- Audit columns on every table
- The full Civil ID check, with the matching birth date
- The automatic loan block for grade F
- The history of each customer's grade, for fraud checks or historical analysis
- The rate limit on login
- A list of a bank's customers, because a bank needs it before it can check their grades
- Endpoints to create and update customers, list loans and users, and manage court cases
- The Bruno collection, with a folder that shows how a bank uses the API, and the seed script

## Credit grade

The first rule that matches gives the grade ([GradeRules.cs](src/Scoring.Api/GradeRules.cs)).

A **delinquency** is an installment still not fully paid 30 days after its due date. A **guilty verdict** is a court case about a loan that ended as `Guilty`.

| Order | Grade | Rule |
|---|---|---|
| 1 | F | Guilty verdict less than 3 years old on a loan above 10000, or less than 1 year old on another loan |
| 2 | F | More than 3 delinquencies |
| 3 | C | 1 to 3 delinquencies |
| 4 | A | 1 or more open loans |
| 5 | B | No open loans |

The brief leaves two cases open:

- **1 to 3 delinquencies with a pending court case:** C, because F names only guilty verdicts.
- **A loan of exactly 10000:** the 1-year rule, because the 3-year rule says "more than 10000".

The timed job saves the grades, and `POST .../credit-score/recalculate` gives a current one. Both block a customer whose grade is F, so a new F can take up to 60 seconds to stop a loan.

## Security

- **Authentication:** short-lived JWTs signed with PS256. Only the identity service has the private key. Passwords are PBKDF2 hashes.
- **Authorization:** every endpoint needs a role, and an endpoint without a rule is closed. Nobody can change their own rights.
- **Separation of banks:** the bank comes from the token, so a bank sees and creates only its own loans, and lists only its own customers. It can look up any customer and grade, also without a loan at that bank, because it needs both before it lends. In production, each lookup would need the customer's approval ([Users and customers](#users-and-customers)).
- **Service calls:** services use their own token for `/internal` endpoints. No user can have that role.
- **SQL injection:** every query sends its values as parameters. Each service has its own database login.
- **XSS and bad input:** requests are validated before the endpoint runs, and unknown fields are refused. Responses are JSON with a strict content security policy.
- **Password guessing:** rate limiting on the identity service allows 20 login requests per minute for each client address, then answers 429.

## Project layout

```text
src/       the four services, and Common for the shared setup
tests/     unit tests and end-to-end tests
db/        database creation
seed/      demo data
docs/      OpenAPI files, the database diagram and the tutor walkthrough
bruno/     ready-made API requests
scripts/   seed.sh, add-migration.sh, generate-openapi.sh
```

To change the code, you need the .NET 11 SDK. Every development build writes the OpenAPI files again.

- **New service:** a project named `src/<Name>.Api` gets its packages, settings and seed file from [src/Directory.Build.props](src/Directory.Build.props).
- **New migration:** `./scripts/add-migration.sh Loan AddLoanPurpose`
