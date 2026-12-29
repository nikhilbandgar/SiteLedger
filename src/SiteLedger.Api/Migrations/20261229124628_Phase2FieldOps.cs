using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class Phase2FieldOps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contractors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractorCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    TradeSpecialty = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ContactPerson = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Phone = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    TaxRegistrationNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PanNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Address = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contractors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "daily_progress_reports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Weather = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WorkSummary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ZoneOrFloor = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ProgressPercentDelta = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    MachineryNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    BlockersOrDelays = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_progress_reports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_daily_progress_reports_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "labour_muster_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractorId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Trade = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    SkillLevel = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WorkerCount = table.Column<int>(type: "integer", nullable: false),
                    DailyWageRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OvertimeHours = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_labour_muster_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_labour_muster_entries_contractors_ContractorId",
                        column: x => x.ContractorId,
                        principalTable: "contractors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_labour_muster_entries_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "snag_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnagNumber = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ZoneOrFloor = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    AssignedContractorId = table.Column<Guid>(type: "uuid", nullable: true),
                    BeforeDocumentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AfterDocumentId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RaisedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    VerifiedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RectifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_snag_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_snag_items_contractors_AssignedContractorId",
                        column: x => x.AssignedContractorId,
                        principalTable: "contractors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_snag_items_site_documents_AfterDocumentId",
                        column: x => x.AfterDocumentId,
                        principalTable: "site_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_snag_items_site_documents_BeforeDocumentId",
                        column: x => x.BeforeDocumentId,
                        principalTable: "site_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_snag_items_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_orders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractorId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ScopeSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RetentionPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TargetEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_orders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_orders_contractors_ContractorId",
                        column: x => x.ContractorId,
                        principalTable: "contractors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_orders_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "dpr_attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    DprId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttachedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dpr_attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_dpr_attachments_daily_progress_reports_DprId",
                        column: x => x.DprId,
                        principalTable: "daily_progress_reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_dpr_attachments_site_documents_SiteDocumentId",
                        column: x => x.SiteDocumentId,
                        principalTable: "site_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_order_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    BoqItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Unit = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    AgreedRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_lines_boq_items_BoqItemId",
                        column: x => x.BoqItemId,
                        principalTable: "boq_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_work_order_lines_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_contractors_CompanyId_ContractorCode",
                table: "contractors",
                columns: new[] { "CompanyId", "ContractorCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_progress_reports_CompanyId_SiteId_ReportDate",
                table: "daily_progress_reports",
                columns: new[] { "CompanyId", "SiteId", "ReportDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_progress_reports_SiteId",
                table: "daily_progress_reports",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_dpr_attachments_DprId_SiteDocumentId",
                table: "dpr_attachments",
                columns: new[] { "DprId", "SiteDocumentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dpr_attachments_SiteDocumentId",
                table: "dpr_attachments",
                column: "SiteDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_labour_muster_entries_CompanyId_SiteId_ContractorId_WorkDat~",
                table: "labour_muster_entries",
                columns: new[] { "CompanyId", "SiteId", "ContractorId", "WorkDate", "Trade", "SkillLevel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_labour_muster_entries_ContractorId",
                table: "labour_muster_entries",
                column: "ContractorId");

            migrationBuilder.CreateIndex(
                name: "IX_labour_muster_entries_SiteId",
                table: "labour_muster_entries",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_AfterDocumentId",
                table: "snag_items",
                column: "AfterDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_AssignedContractorId",
                table: "snag_items",
                column: "AssignedContractorId");

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_BeforeDocumentId",
                table: "snag_items",
                column: "BeforeDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_CompanyId_SiteId_SnagNumber",
                table: "snag_items",
                columns: new[] { "CompanyId", "SiteId", "SnagNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_CompanyId_SiteId_Status",
                table: "snag_items",
                columns: new[] { "CompanyId", "SiteId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_snag_items_SiteId",
                table: "snag_items",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_lines_BoqItemId",
                table: "work_order_lines",
                column: "BoqItemId");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_lines_WorkOrderId",
                table: "work_order_lines",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_work_orders_CompanyId_SiteId_ContractorId",
                table: "work_orders",
                columns: new[] { "CompanyId", "SiteId", "ContractorId" });

            migrationBuilder.CreateIndex(
                name: "IX_work_orders_CompanyId_WorkOrderNumber",
                table: "work_orders",
                columns: new[] { "CompanyId", "WorkOrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_orders_ContractorId",
                table: "work_orders",
                column: "ContractorId");

            migrationBuilder.CreateIndex(
                name: "IX_work_orders_SiteId",
                table: "work_orders",
                column: "SiteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dpr_attachments");

            migrationBuilder.DropTable(
                name: "labour_muster_entries");

            migrationBuilder.DropTable(
                name: "snag_items");

            migrationBuilder.DropTable(
                name: "work_order_lines");

            migrationBuilder.DropTable(
                name: "daily_progress_reports");

            migrationBuilder.DropTable(
                name: "work_orders");

            migrationBuilder.DropTable(
                name: "contractors");
        }
    }
}
