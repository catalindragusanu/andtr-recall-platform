---
title: Security and Access Control
subtitle: Permission matrix, protections, revocation behaviour and security testing
---

## Current release update (14 December 2026)

The application sends a Content-Security-Policy that restricts scripts and styles to the same origin. Project overview requests apply the same employee scope or active customer-share rules as the detail pages, including conditional requests. The customer payload excludes internal notes and comments. The watch panel is shown to the HeartSense creator and requires a device choice in the browser. Readings remain in the current tab and are excluded from customer reports and PDFs.

# 1. Security goals

1. Customers see only reviews explicitly shared with their organisation, and only the content chosen for sharing.
2. Employees cannot see or change other employees' work unless the team enables that policy.
3. Registering or signing in never grants employee privileges.
4. Revoking access takes effect for the next request, for pages, comments and PDFs.
5. Internal notes and internal comments never reach a customer page or a PDF.

# 2. Roles and identity

| Item | Implementation |
|---|---|
| Accounts | ASP.NET Core Identity with the framework password hasher |
| Password rules | At least 8 characters with upper and lower case, digit and symbol |
| Lockout | 5 failed attempts lock the account for 5 minutes |
| Session | Cookie, HttpOnly, SameSite Lax, 8 hours sliding; security stamp re-validated on every request |
| Roles | `Employee` and `Customer`. Roles are assigned only by trusted server code: an approval by an employee, customer creation by an employee, or the demo seeder |
| Customer organisation | Stored on the user record and read from the database on each request |

# 3. Permission matrix

Y = allowed, N = refused, 404 = the server answers as if the record does not exist.

| Action | Anonymous | Pending employee | Customer (own org, shared) | Customer (other org or unshared) | Employee (owner) | Employee (not owner, default policy) |
|---|---|---|---|---|---|---|
| View login and register | Y | Y | Y | Y | Y | Y |
| Search notices, notice details | N | N | N | N | Y | Y |
| Approve registrations, create customer accounts | N | N | N | N | Y | Y |
| View projects dashboard | N | N | N | N | Y (own) | Y (own only) |
| Open a review editor | N | N | N | N | Y | 404 |
| Add or remove notices, rename, set status, save notes | N | N | N | N | Y | 404 |
| Add, edit, delete own employee comments | N | N | N | N | Y | 404 |
| Share and revoke | N | N | N | N | Y | 404 |
| Download employee PDF | N | N | N | N | Y | 404 |
| Open shared review page | N | N | Y | 404 | N | N |
| Comment on a shared review or notice | N | N | Y | 404 | N | N |
| Download customer PDF | N | N | Y | 404 | N | N |
| Edit or delete any comment as a customer | N | N | N | N | N | N |

With the policy `Policy:EmployeesSeeAllWork=true`, the last column changes to Y for viewing and editing reviews, but employees can still edit or delete only their own comments.

# 4. Protections in place

| Threat | Protection |
|---|---|
| Direct URL access to another customer's review or PDF | Customer queries are filtered by the actor's customer organisation and an active share; otherwise 404 |
| Forged form post | Antiforgery validation on every POST (global filter) |
| Privilege escalation by registration | Registration creates a role-less account; the approval action is employee-only |
| Role stale after change | Security stamp updated on approval and re-validated on every request |
| Internal content leaking | Customer review and PDF are built from a copy with internal notes cleared and internal comments removed |
| Comment after revoke, or comment on a removed notice | Share check and insert run in one serializable transaction |
| Brute force | Lockout after 5 failures |
| Open redirect | Return URLs accepted only when local |
| Cross-site scripting | Razor output is HTML-encoded; tested with script content in a comment. Source links from imported data are rendered as links only when they are absolute http/https URLs (`SafeLinks`), so a `javascript:` value can never become clickable |
| SQL injection | EF Core parameterised queries; `LIKE` wildcards in user text are escaped |
| Oversized or malformed input | Length checks and clamped paging; errors shown as messages |
| Clickjacking and sniffing | `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin` |
| Information disclosure through error pages | Empty 4xx/5xx responses are re-executed into a generic friendly page; 404 wording does not reveal whether a record exists |
| Secrets in code | The demo password exists only in `appsettings.Development.json` and is used only when demo seeding is on |

# 5. Revocation behaviour

When an employee revokes a share:

- the customer's next request for the review page, a comment post, or the PDF returns 404;
- the share row is kept with the revocation time and the user who revoked;
- comments already made are kept and remain visible to the employee;
- the review can be shared again later, which creates a new grant.

Revocation cannot recall a PDF the customer has already downloaded. This is stated on the sharing screen.

# 6. Security testing performed

All items below are automated tests that passed on 12 November 2026 (see the Test Plan and Test Report).

| Check | Test |
|---|---|
| Anonymous users are redirected from all protected pages | `Anonymous_users_are_sent_to_login` |
| Registered employee has no access until approved | `Registered_employee_has_no_access_until_approved` |
| Customers cannot use staff pages | `Customers_cannot_use_staff_pages_or_approve_themselves` |
| Unshared review invisible to both customers | `Unshared_review_is_invisible_to_every_customer` |
| Cross-customer reads and forged comment get 404; revoke blocks page, comment and PDF | `Sharing_grants_only_the_owning_customer_and_revocation_blocks…` |
| Other employees cannot open or change my review | `Other_employees_cannot_open_or_change_my_review_by_default` |
| Employees cannot edit others' comments even with the visibility flag on | `Employee_can_still_only_edit_own_comments_with_flag_on` |
| Forged post without antiforgery token | `Forged_post_without_antiforgery_token_is_rejected` |
| Open redirect on login and add-notice | `Login_return_url_must_be_local`, `Add_notice_return_url_open_redirect_is_blocked` |
| Script content is encoded | `Comment_text_is_html_encoded_on_both_sides` |
| Lockout after repeated failures | `Account_lockout_after_repeated_failures` |
| Races: comment versus revoke, comment versus notice removal, double share, heavy mixed load | `RaceTests`, `Concurrent_double_share…`, `Heavy_concurrent…` |

# 7. Known limits and recommendations

- The first two AI code reviews (Codex CLI, read-only) ran after the fixes listed in the Test Plan and Test Report. They found no clear defect in five areas: one customer reaching another's data, a user gaining a higher role, antiforgery, leaks of internal content and open redirects. This is not proof that none exist. The December review's findings are listed in `CODEX_REVIEW_FINDINGS.md`.
- Passwords for customer accounts are set by an employee and shared out of band; there is no password reset or email flow yet.
- There is no audit log beyond share and revoke history.
- HTTPS redirection and HSTS are configured for non-development use; certificates and hosting are outside this project.
- The application has not had a penetration test.
