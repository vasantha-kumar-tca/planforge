# Northmere Citizen Portal - Functional Requirements (fictional sample)

Northmere is a fictional local council. This document describes a single portal where residents find, apply for and track council services, and where staff process the cases that follow. It is synthetic and contains no real data.

## Document status

This is the requirements baseline for the tender. Appendix A lists every service the portal must offer.

<!-- page -->

# 1. Vision

Residents should finish most council business in one visit, on any device, without knowing which department owns the service. Staff should see every case in one place.

- The portal replaces thirty separate web forms and four sign-in systems.
- The portal reduces calls to the contact centre about case status.
- The portal is available to every resident, including those who use assistive technology.

<!-- page -->

# 2. Scope

## 2.1 In scope

- A resident account with one sign-in for every service.
- Online applications, payments, bookings and reports for the services in Appendix A.
- A staff workspace for processing cases.
- Notifications by email and text message.

## 2.2 Out of scope

- Replacing the back-office revenue, housing and case systems; the portal integrates with them.
- Printed forms and counter payments.

<!-- page -->

# 3. Users

## 3.1 Residents

Residents range from first-time digital users to people who manage several households. Many use a phone as their only device.

## 3.2 Staff

Case officers, team leaders and finance staff use the portal at work. Team leaders approve and reassign cases.

## 3.3 Administrators

A small team publishes service pages and manages access.

# 4. Terms

- Service: something the council offers, such as a parking permit.
- Case: one resident request moving through a service.
- Household: the people and addresses a resident account manages.
- Case officer: a staff member who processes cases.

<!-- page -->

# 5. Constraints

- The tender price is fixed and covers delivery and one year of support.
- The portal goes live in two stages: a pilot of five services, then the rest.
- The council owns the code and the data.

<!-- page -->

# 6. Mandated platform

The portal must be built with .NET and Angular, store data in PostgreSQL and run on the council's Azure tenant.

The council already trains staff on this platform and has agreements for it. A supplier that proposes a different platform needs written approval from the head of digital.

<!-- page -->

# 7.1 Resident accounts

This section sets out what the portal does for resident accounts.

- NP-01-01 The portal lets a resident view a resident account at any time.
- NP-01-02 The portal keeps a household profile when the resident leaves and returns later.
- NP-01-03 A member of staff can open a linked family member and see who changed it last.
- NP-01-04 The portal shows a resident account in plain language with no jargon.
- NP-01-05 The portal tells the resident what happens next after a household profile.
- NP-01-06 Changes to a linked family member are recorded with the person and the time.
- NP-01-07 The portal prevents a resident account from being lost if the connection drops.
- NP-01-08 A resident can ask for help with a household profile by phone, chat or in person.
- NP-01-09 The portal explains why a linked family member was refused or delayed.

<!-- page -->

# 7.2 Signing in

This section sets out what the portal does for signing in.

- NP-02-01 The portal lets a resident view a one-time passcode at any time.
- NP-02-02 The portal keeps a trusted device when the resident leaves and returns later.
- NP-02-03 A member of staff can open the sign-in page and see who changed it last.
- NP-02-04 The portal shows a one-time passcode in plain language with no jargon.
- NP-02-05 The portal tells the resident what happens next after a trusted device.
- NP-02-06 Changes to the sign-in page are recorded with the person and the time.
- NP-02-07 The portal prevents a one-time passcode from being lost if the connection drops.
- NP-02-08 A resident can ask for help with a trusted device by phone, chat or in person.
- NP-02-09 The portal explains why the sign-in page was refused or delayed.

<!-- page -->

# 7.3 Applying for services

This section sets out what the portal does for applying for services.

- NP-03-01 The portal lets a resident view a supporting document at any time.
- NP-03-02 The portal keeps an application form when the resident leaves and returns later.
- NP-03-03 A member of staff can open a draft application and see who changed it last.
- NP-03-04 The portal shows a supporting document in plain language with no jargon.
- NP-03-05 The portal tells the resident what happens next after an application form.
- NP-03-06 Changes to a draft application are recorded with the person and the time.
- NP-03-07 The portal prevents a supporting document from being lost if the connection drops.
- NP-03-08 A resident can ask for help with an application form by phone, chat or in person.
- NP-03-09 The portal explains why a draft application was refused or delayed.

<!-- page -->

# 7.4 Paying online

This section sets out what the portal does for paying online.

- NP-04-01 The portal lets a resident view a council tax payment at any time.
- NP-04-02 The portal keeps a parking fine payment when the resident leaves and returns later.
- NP-04-03 A member of staff can open a direct debit and see who changed it last.
- NP-04-04 The portal shows a council tax payment in plain language with no jargon.
- NP-04-05 The portal tells the resident what happens next after a parking fine payment.
- NP-04-06 Changes to a direct debit are recorded with the person and the time.
- NP-04-07 The portal prevents a council tax payment from being lost if the connection drops.
- NP-04-08 A resident can ask for help with a parking fine payment by phone, chat or in person.
- NP-04-09 The portal explains why a direct debit was refused or delayed.

<!-- page -->

# 7.5 Bin and recycling collections

This section sets out what the portal does for bin and recycling collections.

- NP-05-01 The portal lets a resident view a missed-collection report at any time.
- NP-05-02 The portal keeps a bulky waste booking when the resident leaves and returns later.
- NP-05-03 A member of staff can open a collection calendar and see who changed it last.
- NP-05-04 The portal shows a missed-collection report in plain language with no jargon.
- NP-05-05 The portal tells the resident what happens next after a bulky waste booking.
- NP-05-06 Changes to a collection calendar are recorded with the person and the time.
- NP-05-07 The portal prevents a missed-collection report from being lost if the connection drops.
- NP-05-08 A resident can ask for help with a bulky waste booking by phone, chat or in person.
- NP-05-09 The portal explains why a collection calendar was refused or delayed.

<!-- page -->

# 7.6 Planning applications

This section sets out what the portal does for planning applications.

- NP-06-01 The portal lets a resident view a site plan at any time.
- NP-06-02 The portal keeps a planning application when the resident leaves and returns later.
- NP-06-03 A member of staff can open a neighbour notification and see who changed it last.
- NP-06-04 The portal shows a site plan in plain language with no jargon.
- NP-06-05 The portal tells the resident what happens next after a planning application.
- NP-06-06 Changes to a neighbour notification are recorded with the person and the time.
- NP-06-07 The portal prevents a site plan from being lost if the connection drops.
- NP-06-08 A resident can ask for help with a planning application by phone, chat or in person.
- NP-06-09 The portal explains why a neighbour notification was refused or delayed.

<!-- page -->

# 7.7 Housing and benefits

This section sets out what the portal does for housing and benefits.

- NP-07-01 The portal lets a resident view a housing application at any time.
- NP-07-02 The portal keeps a benefit claim when the resident leaves and returns later.
- NP-07-03 A member of staff can open a change of circumstances and see who changed it last.
- NP-07-04 The portal shows a housing application in plain language with no jargon.
- NP-07-05 The portal tells the resident what happens next after a benefit claim.
- NP-07-06 Changes to a change of circumstances are recorded with the person and the time.
- NP-07-07 The portal prevents a housing application from being lost if the connection drops.
- NP-07-08 A resident can ask for help with a benefit claim by phone, chat or in person.
- NP-07-09 The portal explains why a change of circumstances was refused or delayed.

<!-- page -->

# 7.8 Parking permits

This section sets out what the portal does for parking permits.

- NP-08-01 The portal lets a resident view a visitor voucher at any time.
- NP-08-02 The portal keeps a permit renewal when the resident leaves and returns later.
- NP-08-03 A member of staff can open a resident permit and see who changed it last.
- NP-08-04 The portal shows a visitor voucher in plain language with no jargon.
- NP-08-05 The portal tells the resident what happens next after a permit renewal.
- NP-08-06 Changes to a resident permit are recorded with the person and the time.
- NP-08-07 The portal prevents a visitor voucher from being lost if the connection drops.
- NP-08-08 A resident can ask for help with a permit renewal by phone, chat or in person.
- NP-08-09 The portal explains why a resident permit was refused or delayed.

<!-- page -->

# 7.9 Licensing

This section sets out what the portal does for licensing.

- NP-09-01 The portal lets a resident view a licence renewal at any time.
- NP-09-02 The portal keeps a premises licence when the resident leaves and returns later.
- NP-09-03 A member of staff can open a street trading licence and see who changed it last.
- NP-09-04 The portal shows a licence renewal in plain language with no jargon.
- NP-09-05 The portal tells the resident what happens next after a premises licence.
- NP-09-06 Changes to a street trading licence are recorded with the person and the time.
- NP-09-07 The portal prevents a licence renewal from being lost if the connection drops.
- NP-09-08 A resident can ask for help with a premises licence by phone, chat or in person.
- NP-09-09 The portal explains why a street trading licence was refused or delayed.

<!-- page -->

# 7.10 Registrations

This section sets out what the portal does for registrations.

- NP-10-01 The portal lets a resident view a birth registration at any time.
- NP-10-02 The portal keeps a marriage appointment when the resident leaves and returns later.
- NP-10-03 A member of staff can open a death notification and see who changed it last.
- NP-10-04 The portal shows a birth registration in plain language with no jargon.
- NP-10-05 The portal tells the resident what happens next after a marriage appointment.
- NP-10-06 Changes to a death notification are recorded with the person and the time.
- NP-10-07 The portal prevents a birth registration from being lost if the connection drops.
- NP-10-08 A resident can ask for help with a marriage appointment by phone, chat or in person.
- NP-10-09 The portal explains why a death notification was refused or delayed.

<!-- page -->

# 7.11 School admissions

This section sets out what the portal does for school admissions.

- NP-11-01 The portal lets a resident view a preference list at any time.
- NP-11-02 The portal keeps an admission offer when the resident leaves and returns later.
- NP-11-03 A member of staff can open a school application and see who changed it last.
- NP-11-04 The portal shows a preference list in plain language with no jargon.
- NP-11-05 The portal tells the resident what happens next after an admission offer.
- NP-11-06 Changes to a school application are recorded with the person and the time.
- NP-11-07 The portal prevents a preference list from being lost if the connection drops.
- NP-11-08 A resident can ask for help with an admission offer by phone, chat or in person.
- NP-11-09 The portal explains why a school application was refused or delayed.

<!-- page -->

# 7.12 Libraries and leisure

This section sets out what the portal does for libraries and leisure.

- NP-12-01 The portal lets a resident view a leisure membership at any time.
- NP-12-02 The portal keeps a library card when the resident leaves and returns later.
- NP-12-03 A member of staff can open a facility booking and see who changed it last.
- NP-12-04 The portal shows a leisure membership in plain language with no jargon.
- NP-12-05 The portal tells the resident what happens next after a library card.
- NP-12-06 Changes to a facility booking are recorded with the person and the time.
- NP-12-07 The portal prevents a leisure membership from being lost if the connection drops.
- NP-12-08 A resident can ask for help with a library card by phone, chat or in person.
- NP-12-09 The portal explains why a facility booking was refused or delayed.

<!-- page -->

# 7.13 Reporting problems

This section sets out what the portal does for reporting problems.

- NP-13-01 The portal lets a resident view a pothole report at any time.
- NP-13-02 The portal keeps a street light fault when the resident leaves and returns later.
- NP-13-03 A member of staff can open a fly-tipping report and see who changed it last.
- NP-13-04 The portal shows a pothole report in plain language with no jargon.
- NP-13-05 The portal tells the resident what happens next after a street light fault.
- NP-13-06 Changes to a fly-tipping report are recorded with the person and the time.
- NP-13-07 The portal prevents a pothole report from being lost if the connection drops.
- NP-13-08 A resident can ask for help with a street light fault by phone, chat or in person.
- NP-13-09 The portal explains why a fly-tipping report was refused or delayed.

<!-- page -->

# 7.14 Notifications

This section sets out what the portal does for notifications.

- NP-14-01 The portal lets a resident view a text message at any time.
- NP-14-02 The portal keeps a reminder when the resident leaves and returns later.
- NP-14-03 A member of staff can open an email notice and see who changed it last.
- NP-14-04 The portal shows a text message in plain language with no jargon.
- NP-14-05 The portal tells the resident what happens next after a reminder.
- NP-14-06 Changes to an email notice are recorded with the person and the time.
- NP-14-07 The portal prevents a text message from being lost if the connection drops.
- NP-14-08 A resident can ask for help with a reminder by phone, chat or in person.
- NP-14-09 The portal explains why an email notice was refused or delayed.

<!-- page -->

# 7.15 Case tracking

This section sets out what the portal does for case tracking.

- NP-15-01 The portal lets a resident view a case timeline at any time.
- NP-15-02 The portal keeps a case reference when the resident leaves and returns later.
- NP-15-03 A member of staff can open a status update and see who changed it last.
- NP-15-04 The portal shows a case timeline in plain language with no jargon.
- NP-15-05 The portal tells the resident what happens next after a case reference.
- NP-15-06 Changes to a status update are recorded with the person and the time.
- NP-15-07 The portal prevents a case timeline from being lost if the connection drops.
- NP-15-08 A resident can ask for help with a case reference by phone, chat or in person.
- NP-15-09 The portal explains why a status update was refused or delayed.

<!-- page -->

# 7.16 Document upload

This section sets out what the portal does for document upload.

- NP-16-01 The portal lets a resident view an uploaded document at any time.
- NP-16-02 The portal keeps a scanned form when the resident leaves and returns later.
- NP-16-03 A member of staff can open a proof of address and see who changed it last.
- NP-16-04 The portal shows an uploaded document in plain language with no jargon.
- NP-16-05 The portal tells the resident what happens next after a scanned form.
- NP-16-06 Changes to a proof of address are recorded with the person and the time.
- NP-16-07 The portal prevents an uploaded document from being lost if the connection drops.
- NP-16-08 A resident can ask for help with a scanned form by phone, chat or in person.
- NP-16-09 The portal explains why a proof of address was refused or delayed.

<!-- page -->

# 7.17 Appointments

This section sets out what the portal does for appointments.

- NP-17-01 The portal lets a resident view a cancellation at any time.
- NP-17-02 The portal keeps a rescheduled appointment when the resident leaves and returns later.
- NP-17-03 A member of staff can open an appointment slot and see who changed it last.
- NP-17-04 The portal shows a cancellation in plain language with no jargon.
- NP-17-05 The portal tells the resident what happens next after a rescheduled appointment.
- NP-17-06 Changes to an appointment slot are recorded with the person and the time.
- NP-17-07 The portal prevents a cancellation from being lost if the connection drops.
- NP-17-08 A resident can ask for help with a rescheduled appointment by phone, chat or in person.
- NP-17-09 The portal explains why an appointment slot was refused or delayed.

<!-- page -->

# 7.18 Staff workspace

This section sets out what the portal does for staff workspace.

- NP-18-01 The portal lets a resident view an internal note at any time.
- NP-18-02 The portal keeps a staff queue when the resident leaves and returns later.
- NP-18-03 A member of staff can open a case assignment and see who changed it last.
- NP-18-04 The portal shows an internal note in plain language with no jargon.
- NP-18-05 The portal tells the resident what happens next after a staff queue.
- NP-18-06 Changes to a case assignment are recorded with the person and the time.
- NP-18-07 The portal prevents an internal note from being lost if the connection drops.
- NP-18-08 A resident can ask for help with a staff queue by phone, chat or in person.
- NP-18-09 The portal explains why a case assignment was refused or delayed.

<!-- page -->

# 7.19 Approvals

This section sets out what the portal does for approvals.

- NP-19-01 The portal lets a resident view an approval step at any time.
- NP-19-02 The portal keeps an escalation when the resident leaves and returns later.
- NP-19-03 A member of staff can open a delegated approver and see who changed it last.
- NP-19-04 The portal shows an approval step in plain language with no jargon.
- NP-19-05 The portal tells the resident what happens next after an escalation.
- NP-19-06 Changes to a delegated approver are recorded with the person and the time.
- NP-19-07 The portal prevents an approval step from being lost if the connection drops.
- NP-19-08 A resident can ask for help with an escalation by phone, chat or in person.
- NP-19-09 The portal explains why a delegated approver was refused or delayed.

<!-- page -->

# 7.20 Payments reconciliation

This section sets out what the portal does for payments reconciliation.

- NP-20-01 The portal lets a resident view a settlement difference at any time.
- NP-20-02 The portal keeps a refund when the resident leaves and returns later.
- NP-20-03 A member of staff can open a payment file and see who changed it last.
- NP-20-04 The portal shows a settlement difference in plain language with no jargon.
- NP-20-05 The portal tells the resident what happens next after a refund.
- NP-20-06 Changes to a payment file are recorded with the person and the time.
- NP-20-07 The portal prevents a settlement difference from being lost if the connection drops.
- NP-20-08 A resident can ask for help with a refund by phone, chat or in person.
- NP-20-09 The portal explains why a payment file was refused or delayed.

<!-- page -->

# 7.21 Search

This section sets out what the portal does for search.

- NP-21-01 The portal lets a resident view a popular service at any time.
- NP-21-02 The portal keeps a service search when the resident leaves and returns later.
- NP-21-03 A member of staff can open a search suggestion and see who changed it last.
- NP-21-04 The portal shows a popular service in plain language with no jargon.
- NP-21-05 The portal tells the resident what happens next after a service search.
- NP-21-06 Changes to a search suggestion are recorded with the person and the time.
- NP-21-07 The portal prevents a popular service from being lost if the connection drops.
- NP-21-08 A resident can ask for help with a service search by phone, chat or in person.
- NP-21-09 The portal explains why a search suggestion was refused or delayed.

<!-- page -->

# 7.22 Content management

This section sets out what the portal does for content management.

- NP-22-01 The portal lets a resident view a service page at any time.
- NP-22-02 The portal keeps a draft page when the resident leaves and returns later.
- NP-22-03 A member of staff can open a published page and see who changed it last.
- NP-22-04 The portal shows a service page in plain language with no jargon.
- NP-22-05 The portal tells the resident what happens next after a draft page.
- NP-22-06 Changes to a published page are recorded with the person and the time.
- NP-22-07 The portal prevents a service page from being lost if the connection drops.
- NP-22-08 A resident can ask for help with a draft page by phone, chat or in person.
- NP-22-09 The portal explains why a published page was refused or delayed.

<!-- page -->

# 7.23 Translation

This section sets out what the portal does for translation.

- NP-23-01 The portal lets a resident view a language switch at any time.
- NP-23-02 The portal keeps a plain-language summary when the resident leaves and returns later.
- NP-23-03 A member of staff can open a translated page and see who changed it last.
- NP-23-04 The portal shows a language switch in plain language with no jargon.
- NP-23-05 The portal tells the resident what happens next after a plain-language summary.
- NP-23-06 Changes to a translated page are recorded with the person and the time.
- NP-23-07 The portal prevents a language switch from being lost if the connection drops.
- NP-23-08 A resident can ask for help with a plain-language summary by phone, chat or in person.
- NP-23-09 The portal explains why a translated page was refused or delayed.

<!-- page -->

# 7.24 Accessibility

This section sets out what the portal does for accessibility.

- NP-24-01 The portal lets a resident view a high-contrast display at any time.
- NP-24-02 The portal keeps a screen reader user when the resident leaves and returns later.
- NP-24-03 A member of staff can open a keyboard-only user and see who changed it last.
- NP-24-04 The portal shows a high-contrast display in plain language with no jargon.
- NP-24-05 The portal tells the resident what happens next after a screen reader user.
- NP-24-06 Changes to a keyboard-only user are recorded with the person and the time.
- NP-24-07 The portal prevents a high-contrast display from being lost if the connection drops.
- NP-24-08 A resident can ask for help with a screen reader user by phone, chat or in person.
- NP-24-09 The portal explains why a keyboard-only user was refused or delayed.

<!-- page -->

# 7.25 Privacy and consent

This section sets out what the portal does for privacy and consent.

- NP-25-01 The portal lets a resident view a consent record at any time.
- NP-25-02 The portal keeps a data request when the resident leaves and returns later.
- NP-25-03 A member of staff can open a retention period and see who changed it last.
- NP-25-04 The portal shows a consent record in plain language with no jargon.
- NP-25-05 The portal tells the resident what happens next after a data request.
- NP-25-06 Changes to a retention period are recorded with the person and the time.
- NP-25-07 The portal prevents a consent record from being lost if the connection drops.
- NP-25-08 A resident can ask for help with a data request by phone, chat or in person.
- NP-25-09 The portal explains why a retention period was refused or delayed.

<!-- page -->

# 7.26 Audit and logging

This section sets out what the portal does for audit and logging.

- NP-26-01 The portal lets a resident view a security event at any time.
- NP-26-02 The portal keeps an access report when the resident leaves and returns later.
- NP-26-03 A member of staff can open an audit record and see who changed it last.
- NP-26-04 The portal shows a security event in plain language with no jargon.
- NP-26-05 The portal tells the resident what happens next after an access report.
- NP-26-06 Changes to an audit record are recorded with the person and the time.
- NP-26-07 The portal prevents a security event from being lost if the connection drops.
- NP-26-08 A resident can ask for help with an access report by phone, chat or in person.
- NP-26-09 The portal explains why an audit record was refused or delayed.

<!-- page -->

# 7.27 Integration with back-office systems

This section sets out what the portal does for integration with back-office systems.

- NP-27-01 The portal lets a resident view a case system update at any time.
- NP-27-02 The portal keeps a revenue system record when the resident leaves and returns later.
- NP-27-03 A member of staff can open a housing system record and see who changed it last.
- NP-27-04 The portal shows a case system update in plain language with no jargon.
- NP-27-05 The portal tells the resident what happens next after a revenue system record.
- NP-27-06 Changes to a housing system record are recorded with the person and the time.
- NP-27-07 The portal prevents a case system update from being lost if the connection drops.
- NP-27-08 A resident can ask for help with a revenue system record by phone, chat or in person.
- NP-27-09 The portal explains why a housing system record was refused or delayed.

<!-- page -->

# 7.28 Reporting and analytics

This section sets out what the portal does for reporting and analytics.

- NP-28-01 The portal lets a resident view a monthly report at any time.
- NP-28-02 The portal keeps a service dashboard when the resident leaves and returns later.
- NP-28-03 A member of staff can open a completion rate and see who changed it last.
- NP-28-04 The portal shows a monthly report in plain language with no jargon.
- NP-28-05 The portal tells the resident what happens next after a service dashboard.
- NP-28-06 Changes to a completion rate are recorded with the person and the time.
- NP-28-07 The portal prevents a monthly report from being lost if the connection drops.
- NP-28-08 A resident can ask for help with a service dashboard by phone, chat or in person.
- NP-28-09 The portal explains why a completion rate was refused or delayed.

<!-- page -->

# 7.29 Performance

This section sets out what the portal does for performance.

- NP-29-01 The portal lets a resident view a form submission at any time.
- NP-29-02 The portal keeps a search query when the resident leaves and returns later.
- NP-29-03 A member of staff can open a page request and see who changed it last.
- NP-29-04 The portal shows a form submission in plain language with no jargon.
- NP-29-05 The portal tells the resident what happens next after a search query.
- NP-29-06 Changes to a page request are recorded with the person and the time.
- NP-29-07 The portal prevents a form submission from being lost if the connection drops.
- NP-29-08 A resident can ask for help with a search query by phone, chat or in person.
- NP-29-09 The portal explains why a page request was refused or delayed.

<!-- page -->

# 7.30 Availability and recovery

This section sets out what the portal does for availability and recovery.

- NP-30-01 The portal lets a resident view a restore from backup at any time.
- NP-30-02 The portal keeps a planned outage when the resident leaves and returns later.
- NP-30-03 A member of staff can open a failover and see who changed it last.
- NP-30-04 The portal shows a restore from backup in plain language with no jargon.
- NP-30-05 The portal tells the resident what happens next after a planned outage.
- NP-30-06 Changes to a failover are recorded with the person and the time.
- NP-30-07 The portal prevents a restore from backup from being lost if the connection drops.
- NP-30-08 A resident can ask for help with a planned outage by phone, chat or in person.
- NP-30-09 The portal explains why a failover was refused or delayed.

<!-- page -->

# 7.31 Security

This section sets out what the portal does for security.

- NP-31-01 The portal lets a resident view a login attempt at any time.
- NP-31-02 The portal keeps a file upload when the resident leaves and returns later.
- NP-31-03 A member of staff can open a session and see who changed it last.
- NP-31-04 The portal shows a login attempt in plain language with no jargon.
- NP-31-05 The portal tells the resident what happens next after a file upload.
- NP-31-06 Changes to a session are recorded with the person and the time.
- NP-31-07 The portal prevents a login attempt from being lost if the connection drops.
- NP-31-08 A resident can ask for help with a file upload by phone, chat or in person.
- NP-31-09 The portal explains why a session was refused or delayed.

<!-- page -->

# 7.32 Training and support

This section sets out what the portal does for training and support.

- NP-32-01 The portal lets a resident view a staff guide at any time.
- NP-32-02 The portal keeps a support request when the resident leaves and returns later.
- NP-32-03 A member of staff can open a help page and see who changed it last.
- NP-32-04 The portal shows a staff guide in plain language with no jargon.
- NP-32-05 The portal tells the resident what happens next after a support request.
- NP-32-06 Changes to a help page are recorded with the person and the time.
- NP-32-07 The portal prevents a staff guide from being lost if the connection drops.
- NP-32-08 A resident can ask for help with a support request by phone, chat or in person.
- NP-32-09 The portal explains why a help page was refused or delayed.

<!-- page -->

# 7.33 Migration

This section sets out what the portal does for migration.

- NP-33-01 The portal lets a resident view an archived record at any time.
- NP-33-02 The portal keeps a legacy account when the resident leaves and returns later.
- NP-33-03 A member of staff can open a legacy case and see who changed it last.
- NP-33-04 The portal shows an archived record in plain language with no jargon.
- NP-33-05 The portal tells the resident what happens next after a legacy account.
- NP-33-06 Changes to a legacy case are recorded with the person and the time.
- NP-33-07 The portal prevents an archived record from being lost if the connection drops.
- NP-33-08 A resident can ask for help with a legacy account by phone, chat or in person.
- NP-33-09 The portal explains why a legacy case was refused or delayed.

<!-- page -->

# 7.34 Go-live

This section sets out what the portal does for go-live.

- NP-34-01 The portal lets a resident view a pilot service at any time.
- NP-34-02 The portal keeps a release when the resident leaves and returns later.
- NP-34-03 A member of staff can open a rollback and see who changed it last.
- NP-34-04 The portal shows a pilot service in plain language with no jargon.
- NP-34-05 The portal tells the resident what happens next after a release.
- NP-34-06 Changes to a rollback are recorded with the person and the time.
- NP-34-07 The portal prevents a pilot service from being lost if the connection drops.
- NP-34-08 A resident can ask for help with a release by phone, chat or in person.
- NP-34-09 The portal explains why a rollback was refused or delayed.

<!-- page -->

# Appendix A. Service catalogue

The following pages list every service the portal must offer, two to a page. Each entry names who may use the service, which council systems it needs and what data it holds.

<!-- catalogue: northmere-service-catalogue.csv -->
