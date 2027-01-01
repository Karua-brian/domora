# DOMORA

## Product Experience & Design Specification

**Product:** Domora  
**Tagline:** An OS for property businesses.  
**Document:** Product Experience & Design Specification  
**Version:** 1.0  
**Status:** Proposed design baseline  
**Date:** 1 January 2027

---

# 1. Product Vision

Domora is an operating system for property businesses.

Its purpose is to help property owners, managers and finance teams manage their property operations through one reliable, understandable and integrated platform.

The product should bring together:

- Property and unit management.
- Tenant identity and relationships.
- Lease management.
- Invoicing and billing.
- Payment recording and allocation.
- Rent collection and arrears.
- Business reporting.
- Operational oversight.

Domora should prioritize operational clarity, financial accuracy, security and ease of use.

The interface must help users understand their business, identify problems and take appropriate action.

## 1.1 Product Experience Principles

1. Business functionality before visual decoration.
2. Readability before visual complexity.
3. Financial accuracy before attractive presentation.
4. Consistency across all application modules.
5. Clear navigation and predictable interactions.
6. Security and authorization at every relevant operation.
7. Responsive design across desktop, tablet and mobile.
8. Progressive enhancement rather than unnecessary complexity.

# 2. Visual Identity

## 2.1 Design Direction

Domora will use a warm-neutral visual identity.

The default application theme should avoid pure-white backgrounds and excessively dark interfaces.

The intended appearance is:

- Professional.
- Modern.
- Calm.
- Readable.
- Minimal without feeling empty.
- Suitable for extended daily business use.

## 2.2 Core Colour Palette

| Purpose | Proposed colour | Hex |
| --- | --- | --- |
| Main background | Warm ivory | #F5F3EF |
| Card surfaces | White | #FFFFFF |
| Primary typography | Charcoal | #242424 |
| Brand accent | Burnt orange | #E47736 |
| Borders | Warm grey | #DCD8D0 |
| Secondary accent | Muted sage | #64736A |

These are initial design tokens and should be validated for contrast and usability before implementation.

## 2.3 Financial Colour Semantics

Financial colours must communicate consistent meanings throughout the application.

| Colour | Semantic purpose |
| --- | --- |
| Green | Money received and positive financial movement |
| Red | Money spent, negative financial movement and overdue attention |
| Amber | Pending operations and warnings |
| Grey / Sage | Neutral or informational states |
| Burnt orange | Domora branding and primary actions |

Important distinctions:

- Money received is not necessarily profit.
- Money spent is not necessarily a loss.
- An unpaid invoice represents an outstanding receivable, not automatically a loss.
- A payment awaiting allocation is different from an unpaid invoice.
- A positive account balance must not automatically be interpreted as income.

Financial direction and operational status must be represented separately.

Colour must never be the only indicator. Use labels, icons and numerical values.

# 3. Application Information Architecture

The proposed primary navigation is:

1. Dashboard
2. Properties
3. Tenants
4. Leases
5. Invoices
6. Payments
7. Reports
8. Notifications
9. Settings

The final navigation must reflect verified capabilities, authorization and actual product workflows.

Unavailable or incomplete modules must not appear as functioning features.

## 3.1 Application Shell

The application should contain:

- Persistent primary navigation.
- Organization context.
- Page title and contextual description.
- Global search.
- Notification access.
- User profile and account controls.
- Main content area.
- Contextual actions.

Navigation should be consistent across modules.

On smaller screens, the navigation should adapt to a mobile-friendly layout.

# 4. Dashboard Experience

The dashboard should provide an operational overview of the property business.

## 4.1 Proposed Dashboard Metrics

- Total properties.
- Total units.
- Occupied units.
- Vacant units.
- Occupancy rate.
- Rent billed.
- Payments received.
- Outstanding receivables.
- Collection rate.

Each metric must have a documented definition, calculation period and underlying data source.

Metrics should not be fabricated or calculated from unrelated records.

## 4.2 Dashboard Sections

**Financial overview**

Show billing, collections and outstanding receivables.

**Property performance**

Show occupancy and vacancy information.

**Recent activity**

Display relevant business events.

**Upcoming events**

Show approaching lease expirations and relevant deadlines.

**Needs attention**

Identify actionable operational and financial issues.

Dashboard information should be organization-scoped and permission-aware.

# 5. Action Centre

The Action Centre should help managers identify matters requiring attention.

Potential items include:

- Overdue invoices.
- Upcoming payment deadlines.
- Expiring leases.
- Vacant units.
- Unallocated payments.
- Outstanding administrative tasks.
- Maintenance issues, when that capability exists.

Each item should:

1. Explain the issue.
2. Identify the affected record.
3. Show its urgency.
4. Provide an appropriate action.
5. Respect user permissions.

Notifications and action items must be based on actual system records.

# 6. Core Module Experience

## 6.1 Properties

The property module should provide:

- Property listing.
- Property details.
- Associated units.
- Occupancy information.
- Associated leases.
- Property-level reporting where supported.

## 6.2 Tenants

Tenant profiles should bring together:

- Identity information.
- Associated leases.
- Co-tenancy relationships.
- Primary billing contact information.
- Relevant payment history.
- Associated documents, when supported.
- Activity history.

Important architectural rule:

Financial obligations belong to leases. A primary billing contact must not automatically be treated as the sole owner of all financial obligations associated with a lease.

The interface must preserve the existing tenant and lease relationship model.

## 6.3 Leases

Lease management should support the actual established business rules.

Potential interface capabilities:

- Lease listing.
- Lease details.
- Associated tenants.
- Primary billing contact.
- Lease terms.
- Billing information.
- Invoice history.
- Payment and allocation history.
- Renewal and termination operations where supported.

Lease changes must respect authorization and financial integrity.

## 6.4 Invoices

Invoice screens should provide:

- Invoice reference.
- Associated lease.
- Billing period.
- Amount.
- Due date.
- Outstanding amount.
- Payment status.
- Relevant history.

Potential actions:

- View invoice.
- Record payment where permitted.
- Inspect allocations.
- Void invoice where permitted.

Voiding must preserve established financial and audit rules. It must not be implemented as ordinary record deletion.

## 6.5 Payments

Payment screens should provide:

- Payment reference.
- Amount.
- Payment date.
- Payment method.
- Associated lease or tenant context.
- Allocation status.
- Allocation history.

The interface must distinguish recorded payments from allocated payments.

Duplicate submissions and incorrect allocations must be prevented through appropriate backend safeguards.

## 6.6 Reports

Proposed reporting capabilities:

- Rent collection.
- Outstanding receivables.
- Arrears.
- Occupancy.
- Income and expenses, where supported.
- Property performance.
- Payment allocation.

Reports must reconcile with underlying financial records.

Export functionality should be introduced when there is a defined business need and appropriate access control.

# 7. Data Tables and Forms

## 7.1 Data Tables

Shared table components should support appropriate combinations of:

- Search.
- Filtering.
- Sorting.
- Pagination.
- Clear status indicators.
- Column alignment.
- Responsive presentation.
- Bulk operations where safe.
- Export where supported.

Financial amounts should use consistent currency formatting and right alignment.

Tables should remain usable with large datasets.

## 7.2 Forms

Forms should provide:

- Clear field labels.
- Required-field indicators.
- Inline validation.
- Helpful error messages.
- Appropriate defaults.
- Protection against accidental duplicate submission.
- Preservation of entered information after recoverable errors.
- Confirmation for destructive or irreversible operations.

Validation must exist at the backend. Frontend validation is supplementary.

# 8. Search and Navigation

A global search experience should eventually support:

- Properties.
- Units.
- Tenants.
- Leases.
- Invoices.
- Payments.

Search results must respect organization isolation and user authorization.

Search should lead users directly to relevant records.

A quick-action interface may be considered later.

# 9. Activity and Auditability

The product should distinguish:

**Activity feed**

A convenient overview of relevant business events.

**Audit history**

A reliable record of important changes and operations.

Audit history should preserve appropriate information about:

- Actor.
- Organization.
- Action.
- Affected record.
- Timestamp.
- Relevant before-and-after values.

Audit records must not be treated as ordinary editable activity feed entries.

# 10. Roles and User Experiences

The interface should adapt to existing authorization boundaries.

Potential experiences:

| Role | Primary focus |
| --- | --- |
| Owner | Business overview and performance |
| Manager | Property operations and tenant management |
| Finance | Invoicing, payments, arrears and reconciliation |
| Member | Authorized operational activities |

These are experience descriptions, not new authorization grants.

The backend remains authoritative for permissions.

The frontend must never rely on hiding a button as its only security mechanism.

# 11. Notifications

Potential notification channels:

- In-app.
- Email.
- SMS.
- WhatsApp, subject to commercial and technical evaluation.

Notification categories may include:

- Financial.
- Lease-related.
- Property operations.
- Administrative.

Users should eventually have appropriate notification preferences.

Notifications must avoid unnecessary repetition and should link to relevant records where authorized.

# 12. Shared Design System

Domora should use reusable components rather than independently designing every screen.

Initial component categories:

- Navigation.
- Buttons.
- Forms.
- Tables.
- Financial cards.
- Status badges.
- Modals.
- Confirmation dialogs.
- Notifications.
- Empty states.
- Loading states.
- Error states.
- Charts.
- Search interfaces.

Shared components should have documented behaviour and consistent styling.

The design system should support future dark-theme experimentation without requiring every screen to be redesigned.

# 13. Accessibility and Responsive Design

The application should support:

- Readable typography.
- Sufficient text contrast.
- Keyboard navigation.
- Visible focus states.
- Accessible form labels.
- Non-colour status indicators.
- Responsive layouts.
- Touch-friendly controls.
- Understandable error messages.

Desktop is an important management environment, but mobile usability must not be neglected.

# 14. System States and Error Handling

Every major screen should account for:

**Skeleton Loading**

Display a meaningful skeleton loading state.

**Empty**

Explain why no records are displayed and provide an appropriate next step.

**Error**

Explain the problem without exposing sensitive technical information.

**Success**

Confirm completed operations.

**Permission denied**

Explain that the user does not have permission to perform the operation.

**Session expired**

Provide a safe authentication recovery path.

Frontend state must accurately reflect backend outcomes.

# 15. Security and Engineering Constraints

All frontend development must preserve:

- Organization isolation.
- Authentication.
- Existing role-based authorization.
- PostgreSQL Row-Level Security boundaries.
- Financial integrity.
- Transaction consistency.
- Idempotency where required.
- Auditability.
- Database constraints.
- Existing business rules.

The frontend must not independently recreate authoritative financial calculations.

The API and application layers remain responsible for business validation and authorization.

No frontend redesign should weaken existing security guarantees.

# 16. Performance and Operational Considerations

The interface should prioritize:

- Efficient API requests.
- Pagination for large collections.
- Avoiding unnecessary repeated requests.
- Sensible caching where safe.
- Lightweight assets.
- Responsive image loading.
- Minimal animation.
- Graceful network failure handling.

3D rendering is not a requirement for the core management application.

Advanced visual effects should only be introduced when they improve the actual user experience.

# 17. Product Delivery Priorities

## Priority 1: Commercially useful foundation

- Application shell.
- Design system.
- Authentication experience.
- Dashboard.
- Properties and units.
- Tenants and leases.
- Invoices and payments.
- Responsive layouts.
- Core loading, error and empty states.

## Priority 2: Operational efficiency

- Action Centre.
- Global search.
- Activity history.
- Improved data tables.
- Notifications.
- Useful exports.

## Priority 3: Business intelligence

- Advanced reports.
- Property performance.
- Financial analytics.
- Additional management insights.

## Priority 4: Advanced experience

- Optional dark theme.
- Advanced mobile experience.
- External integrations.
- Automated reminders.
- Enhanced analytics.
- Additional workflow automation.

Priorities may change based on client requirements, operational risks and verified product readiness.

# 18. Implementation Rules for Codex

Before implementing any design feature:

1. Inspect the existing repository.
2. Identify the existing frontend architecture.
3. Understand relevant backend endpoints and contracts.
4. Identify existing components and avoid unnecessary duplication.
5. Confirm authorization and organization boundaries.
6. Break implementation into small verifiable slices.
7. Preserve existing business rules.
8. Implement appropriate loading, error and empty states.
9. Build and run focused tests.
10. Review changes before accepting them.

Do not introduce a new frontend framework, state-management library or design dependency without establishing a genuine need.

Do not generate fake functionality to make screens appear complete.

Do not modify backend business logic simply to accommodate a visual design.

# 19. Outstanding Product Decisions

The following decisions require further investigation:

- Actual frontend framework and architecture.
- Existing application screen coverage.
- Client's most important daily workflows.
- Property and unit management requirements.
- Maintenance-management scope.
- Document management requirements.
- Notification delivery requirements.
- Reporting and export requirements.
- Mobile usage expectations.
- Organization onboarding experience.
- Final design-token validation.

These decisions must be informed by repository evidence and real business requirements.

# 20. Definition of a Successful Product Experience

Domora's interface is successful when a property manager can:

1. Understand the state of the business.
2. Find relevant properties, tenants and leases.
3. Understand outstanding financial obligations.
4. Record and inspect financial transactions safely.
5. Identify matters requiring attention.
6. Complete routine operations without unnecessary navigation.
7. Trust the accuracy and traceability of displayed information.

The product must be usable, reliable, secure and commercially meaningful.

---

**DOMORA**

*An OS for property businesses.*

**Understand. Design. Build. Verify. Learn.**
