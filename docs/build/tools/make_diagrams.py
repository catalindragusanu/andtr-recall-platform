"""Draws the ERD and MVC class diagrams used in the individual report."""
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch

OUT = "../diagrams/"


def box(ax, x, y, w, title, rows, head="#1f4e79", fs=7.5):
    """Draw an entity box: coloured title bar plus one line per row."""
    h = 0.34 + 0.27 * len(rows)
    ax.add_patch(FancyBboxPatch((x, y - h), w, h, boxstyle="round,pad=0.01", fc="white", ec=head, lw=1.2))
    ax.add_patch(FancyBboxPatch((x, y - 0.34), w, 0.34, boxstyle="round,pad=0.01", fc=head, ec=head))
    ax.text(x + w / 2, y - 0.17, title, ha="center", va="center", color="white", fontsize=fs + 1, weight="bold")
    for i, r in enumerate(rows):
        ax.text(x + 0.08, y - 0.34 - 0.27 * (i + 0.55), r, fontsize=fs, va="center", family="monospace")
    return (x, y, w, h)


def link(ax, ca, cb, label="", sa="1", sb="N"):
    """Join two points on box edges, with cardinality labels at each end."""
    ax.plot([ca[0], cb[0]], [ca[1], cb[1]], color="#444", lw=1, zorder=0)
    for t, s in ((0.1, sa), (0.9, sb)):
        ax.text(ca[0] + (cb[0] - ca[0]) * t + 0.06, ca[1] + (cb[1] - ca[1]) * t + 0.08, s, fontsize=8, weight="bold", color="#b03a2e")
    if label:
        ax.text((ca[0] + cb[0]) / 2, (ca[1] + cb[1]) / 2, label, fontsize=7, ha="center", va="center", style="italic",
                color="#333", bbox=dict(fc="white", ec="none", pad=0.6))


# ---------------- ERD ----------------
fig, ax = plt.subplots(figsize=(13, 9.6))
ax.set_xlim(0, 13); ax.set_ylim(0, 9.6); ax.axis("off")
box(ax, 0.2, 9.3, 3.0, "Customer", ["PK CustomerId", "Name (200)", "CreatedAt"])
box(ax, 0.2, 6.4, 3.0, "AspNetUsers", ["PK Id", "DisplayName (120)", "FK CustomerId (null)", "EmployeeRequested", "Email, PasswordHash", "CreatedAt"], "#6c3483")
box(ax, 4.6, 9.3, 3.4, "Project", ["PK ProjectId", "FK CustomerId", "FK CreatedByUserId", "Name  UQ(CustomerId,Name)", "DeviceDescription (2000)", "CreatedAt"])
box(ax, 4.6, 6.2, 3.4, "Review", ["PK ReviewId", "FK ProjectId", "FK OwnerId", "Name  UQ(ProjectId,Name)", "Status CHECK In progress|Done", "Summary, InternalNotes", "CreatedAt, CompletedAt"])
box(ax, 9.4, 9.3, 3.4, "Notice (imported, read-only)", ["PK NoticeId", "SourceKey UQ", "RecallNumber (index)", "ProductCode, RecallClass", "FirmName, TradeName", "ManufacturerRecallReason", "Classification/Posted dates"], "#1e8449")
box(ax, 9.4, 6.2, 3.4, "ReviewNotice", ["PK,FK ReviewId", "PK,FK NoticeId", "AddedAt", "AddedByUserId"], "#b9770e")
box(ax, 4.6, 3.15, 3.4, "Comment", ["PK CommentId", "FK ReviewId", "FK NoticeId (null)", "FK AuthorId", "Body (2000), IsInternal", "CreatedAt, EditedAt"], "#b9770e")
box(ax, 9.4, 3.6, 3.4, "ReviewShare", ["PK ReviewShareId", "FK ReviewId", "FK CustomerId", "GrantedAt, RevokedAt", "GrantedBy, RevokedBy", "UQ(ReviewId,CustomerId)", "  where RevokedAt is null"], "#b9770e")
link(ax, (3.2, 8.6), (4.6, 8.6), "owns")
link(ax, (1.7, 8.15), (1.7, 6.4), "customer users")
link(ax, (3.2, 5.9), (4.6, 7.6), "creates")
link(ax, (3.2, 5.2), (4.6, 5.2), "owns")
link(ax, (1.7, 4.44), (4.6, 2.4), "writes")
link(ax, (6.3, 7.34), (6.3, 6.2), "contains")
link(ax, (8.0, 5.2), (9.4, 5.5), "selected in")
link(ax, (11.1, 7.07), (11.1, 6.2), "is selected in", "1", "N")
link(ax, (6.3, 3.97), (6.3, 3.15), "has")
link(ax, (8.0, 4.4), (9.4, 3.2), "granted via")
ax.text(0.2, 0.8, "Cascade delete: Project -> Review -> {ReviewNotice, Comment, ReviewShare}.  Restrict: users, notices, customers.\n"
        "Also: Customer 1-N ReviewShare (FK CustomerId); Notice 0..1-N Comment (optional target, validated in WorkspaceService).", fontsize=8, style="italic", va="top")
ax.text(0.2, 0.1, "Figure: Entity relationship diagram (SQL Server, EF Core 10 migration InitialCreate)", fontsize=9, weight="bold")
fig.savefig(OUT + "erd.png", dpi=170, bbox_inches="tight"); plt.close(fig)

# ---------------- MVC ----------------
fig, ax = plt.subplots(figsize=(13.4, 6.2))
ax.set_xlim(0, 13.6); ax.set_ylim(0, 6.2); ax.axis("off")
cols = [
    (0.2, "VIEWS (Razor)", "#1e8449", ["Account: Login, Register,", "  Pending, AccessDenied", "Staff: Approvals, CreateCustomer", "Notices: Index, Details", "Projects: Index, Details", "Reviews: Details, Share,", "  ConfirmRemove", "Customer: Index, Project, Review", "Shared: _Layout, _NoticeFacts"]),
    (3.6, "CONTROLLERS", "#1f4e79", ["HomeController", "AccountController", "StaffController  [Employee]", "NoticesController  [Employee]", "ProjectsController  [Employee]", "ReviewsController  [Employee]", "CustomerController  [Customer]", "(all in AppControllers.cs)"]),
    (7.0, "SERVICES", "#6c3483", ["CurrentActor", "WorkspaceService", "NoticeSearchService", "ReportService (QuestPDF)", "CatalogImporter", "DbSeeder"]),
    (10.4, "MODELS / DATA", "#b9770e", ["ApplicationUser, Customer", "Project, Review", "Notice, ReviewNotice", "Comment, ReviewShare", "ViewModels/*", "ApplicationDbContext", "Migrations -> SQL Server"]),
]
for x, t, c, rows in cols:
    box(ax, x, 5.9, 2.9, t, rows, c, fs=8)
for x in (3.1, 6.5, 9.9):
    ax.annotate("", xy=(x + 0.5, 4.6), xytext=(x, 4.6), arrowprops=dict(arrowstyle="<->", lw=1.6, color="#333"))
ax.text(0.2, 1.1, "Request flow: Browser -> routing, cookie auth, antiforgery -> Controller (role check, bind input) -> Service (data-scope rules, validation,\n"
        "transactions) -> SQL Server. The controller returns a Razor view built from a view model, or a PDF.\n"
        "Rule: controllers stay thin; every rule about who may see or change data lives in the services; out-of-scope records return 404.",
        fontsize=9, va="top")
ax.text(0.2, 0.15, "Figure: MVC class structure", fontsize=9, weight="bold")
fig.savefig(OUT + "mvc.png", dpi=170, bbox_inches="tight"); plt.close(fig)
print("ok")
