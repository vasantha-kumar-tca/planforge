# Ledgerline Payments - Functional Requirements (fictional sample)

Ledgerline is a fictional fintech start-up that lets small businesses collect card and bank payments, hold balances and pay out to suppliers. This document lists what the first release must do.

## Purpose

The release replaces a spreadsheet-based back office with a payment ledger, an event stream for downstream systems and a back-office application for the operations team.

## Audience

Product owners, the engineering team and the compliance officer read this document. It contains no real customer data.

<!-- page -->

# 1. Payment ledger

## 1.1 Ledger design

The payment ledger is written in Go.

- LG-1 Every payment, refund, fee and payout is a double-entry posting that balances to zero.
- LG-2 Postings are append-only; a correction is a new posting that reverses the old one.
- LG-3 An account balance is the sum of its postings and can be rebuilt from them at any time.
- LG-4 A posting carries a currency, an amount in minor units, a timestamp and the identifier of the payment that caused it.

## 1.2 Consistency

- LG-5 A payment is posted exactly once even when the same request arrives several times.
- LG-6 Two postings for one payment succeed together or not at all.
- LG-7 The ledger rejects a posting that would take a customer balance below its overdraft limit.

<!-- page -->

## 1.3 Reconciliation

- LG-8 Each night the ledger is compared with the acquiring bank's settlement file.
- LG-9 Differences are listed with the payment, the amount and the likely cause.
- LG-10 An operator can mark a difference as explained and add a note.
- LG-11 The reconciliation report is ready before eight in the morning local time.

## 1.4 Performance

- LG-12 The ledger accepts at least two hundred postings per second.
- LG-13 A balance query answers in under one hundred milliseconds for ninety-five percent of requests.
- LG-14 The ledger can be restored from backup within one hour.

<!-- page -->

# 2. Event streaming

## 2.1 Events

Payment events are published to a Kafka event stream so that other systems react without polling the ledger.

- EV-1 Every posting produces one event with the same identifier and the same amounts.
- EV-2 Events for one account are delivered in the order they were posted.
- EV-3 A consumer that is offline for a day catches up without losing events.
- EV-4 Events never contain full card numbers or bank passwords.

## 2.2 Consumers

- EV-5 The notification service sends a receipt when a payment succeeds.
- EV-6 The risk service reads events to spot unusual spending.
- EV-7 The reporting service builds daily totals per merchant.

<!-- page -->

## 2.3 Operations of the stream

- EV-8 Event backlog per consumer is visible to the operations team.
- EV-9 An event that cannot be processed is parked and shown with the reason.
- EV-10 A parked event can be replayed after the cause is fixed.
- EV-11 Event schemas are versioned and changes stay compatible with older consumers.

# 3. Back office

## 3.1 Screens

The back office is an Angular application used by the operations team.

- BO-1 Operators search payments by merchant, amount, date range or status.
- BO-2 A payment page shows its postings, its events and its history.
- BO-3 Operators refund a payment in full or in part.
- BO-4 Refunds above a limit need a second operator to approve them.

<!-- page -->

## 3.2 Merchants

- BO-5 Operators create, suspend and close merchant accounts.
- BO-6 Suspending a merchant stops new payments and keeps payouts running.
- BO-7 Each merchant has a payout schedule that operators can change.
- BO-8 A merchant's fee plan is shown with the date it started.

## 3.3 Reporting

- BO-9 Operators export payments and payouts as a spreadsheet for any date range.
- BO-10 A dashboard shows today's volume, refunds and failed payments.
- BO-11 Every export is logged with who ran it and when.

<!-- page -->

# 4. Security and compliance

## 4.1 Access

- SC-1 Operators sign in with the company single sign-on and a second factor.
- SC-2 Roles limit who can refund, who can approve and who can only read.
- SC-3 Every change in the back office is recorded with the operator and the time.

## 4.2 Data protection

- SC-4 Personal data is encrypted at rest and in transit.
- SC-5 A merchant's data is deleted or anonymised on request within thirty days.
- SC-6 Support staff see masked card numbers only.

<!-- page -->

## 4.3 Audit

- SC-7 The compliance officer can list every refund above a limit for any period.
- SC-8 Audit records cannot be edited or deleted by operators.
- SC-9 Audit records are kept for seven years.

# 5. Delivery

## 5.1 Release plan

- DL-1 The first release covers card payments, the ledger, the event stream and the back office.
- DL-2 Bank transfers and payouts to suppliers follow in the second release.
- DL-3 The first release is tested with one pilot merchant for four weeks.

<!-- page -->

## 5.2 Environments

- DL-4 Development, test and production environments are separate.
- DL-5 Every deployment is automated and can be rolled back.
- DL-6 Production changes happen outside merchant trading hours.

## 5.3 Support

- DL-7 Operations has a runbook for every alert.
- DL-8 Incidents are reviewed within five working days.
- DL-9 Merchants are told about incidents that affect their payments.

<!-- page -->

# 6. Non-functional requirements

- NF-1 The back office works on the current versions of Chrome, Edge and Firefox.
- NF-2 The back office meets accessibility level AA.
- NF-3 Availability of payment acceptance is at least 99.9 percent per month.
- NF-4 Logs and metrics for the ledger, the stream and the back office are collected in one place.
- NF-5 Dependencies are scanned for known vulnerabilities on every build.

<!-- page -->

# 7. Glossary

- Ledger: the record of every posting that moves money between accounts.
- Posting: one entry in the ledger with an amount, a currency and an account.
- Payout: money sent from a merchant's balance to their bank account.
- Reconciliation: comparing the ledger with the bank's settlement file.
- Operator: an employee who uses the back office.

# 8. Open questions

- Which acquiring bank does the pilot use?
- Does the second release need instant payouts?
- Who approves refunds outside office hours?
