using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class SyncPhase1ErpFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectAssignments_Projects_ProjectId",
                table: "ProjectAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectAssignments_users_UserId",
                table: "ProjectAssignments");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMilestones_Projects_ProjectId",
                table: "ProjectMilestones");

            migrationBuilder.DropForeignKey(
                name: "FK_sites_Projects_ProjectId",
                table: "sites");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Projects",
                table: "Projects");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ProjectMilestones",
                table: "ProjectMilestones");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ProjectAssignments",
                table: "ProjectAssignments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ModulePermissions",
                table: "ModulePermissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ExpenseCategories",
                table: "ExpenseCategories");

            migrationBuilder.RenameTable(
                name: "Projects",
                newName: "projects");

            migrationBuilder.RenameTable(
                name: "ProjectMilestones",
                newName: "project_milestones");

            migrationBuilder.RenameTable(
                name: "ProjectAssignments",
                newName: "project_assignments");

            migrationBuilder.RenameTable(
                name: "ModulePermissions",
                newName: "module_permissions");

            migrationBuilder.RenameTable(
                name: "ExpenseCategories",
                newName: "expense_categories");

            migrationBuilder.RenameIndex(
                name: "IX_ProjectMilestones_ProjectId",
                table: "project_milestones",
                newName: "IX_project_milestones_ProjectId");

            migrationBuilder.RenameIndex(
                name: "IX_ProjectAssignments_UserId",
                table: "project_assignments",
                newName: "IX_project_assignments_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_ProjectAssignments_ProjectId",
                table: "project_assignments",
                newName: "IX_project_assignments_ProjectId");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "projects",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "ProjectCode",
                table: "projects",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "projects",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Location",
                table: "projects",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "projects",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CompletionPercent",
                table: "projects",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "ClientName",
                table: "projects",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ClientEmail",
                table: "projects",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ClientContactPhone",
                table: "projects",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "ApprovedBudget",
                table: "projects",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "projects",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "WeightPercent",
                table: "project_milestones",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "project_milestones",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "project_milestones",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CompletionPercent",
                table: "project_milestones",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "Role",
                table: "module_permissions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "ModuleKey",
                table: "module_permissions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "expense_categories",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "expense_categories",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_projects",
                table: "projects",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_project_milestones",
                table: "project_milestones",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_project_assignments",
                table: "project_assignments",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_module_permissions",
                table: "module_permissions",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_expense_categories",
                table: "expense_categories",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_projects_CompanyId_ProjectCode",
                table: "projects",
                columns: new[] { "CompanyId", "ProjectCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_assignments_CompanyId_ProjectId_UserId",
                table: "project_assignments",
                columns: new[] { "CompanyId", "ProjectId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_module_permissions_CompanyId_Role_ModuleKey",
                table: "module_permissions",
                columns: new[] { "CompanyId", "Role", "ModuleKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_expense_categories_CompanyId_Name",
                table: "expense_categories",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_project_assignments_projects_ProjectId",
                table: "project_assignments",
                column: "ProjectId",
                principalTable: "projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_project_assignments_users_UserId",
                table: "project_assignments",
                column: "UserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_project_milestones_projects_ProjectId",
                table: "project_milestones",
                column: "ProjectId",
                principalTable: "projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_sites_projects_ProjectId",
                table: "sites",
                column: "ProjectId",
                principalTable: "projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_project_assignments_projects_ProjectId",
                table: "project_assignments");

            migrationBuilder.DropForeignKey(
                name: "FK_project_assignments_users_UserId",
                table: "project_assignments");

            migrationBuilder.DropForeignKey(
                name: "FK_project_milestones_projects_ProjectId",
                table: "project_milestones");

            migrationBuilder.DropForeignKey(
                name: "FK_sites_projects_ProjectId",
                table: "sites");

            migrationBuilder.DropPrimaryKey(
                name: "PK_projects",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "IX_projects_CompanyId_ProjectCode",
                table: "projects");

            migrationBuilder.DropPrimaryKey(
                name: "PK_project_milestones",
                table: "project_milestones");

            migrationBuilder.DropPrimaryKey(
                name: "PK_project_assignments",
                table: "project_assignments");

            migrationBuilder.DropIndex(
                name: "IX_project_assignments_CompanyId_ProjectId_UserId",
                table: "project_assignments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_module_permissions",
                table: "module_permissions");

            migrationBuilder.DropIndex(
                name: "IX_module_permissions_CompanyId_Role_ModuleKey",
                table: "module_permissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_expense_categories",
                table: "expense_categories");

            migrationBuilder.DropIndex(
                name: "IX_expense_categories_CompanyId_Name",
                table: "expense_categories");

            migrationBuilder.RenameTable(
                name: "projects",
                newName: "Projects");

            migrationBuilder.RenameTable(
                name: "project_milestones",
                newName: "ProjectMilestones");

            migrationBuilder.RenameTable(
                name: "project_assignments",
                newName: "ProjectAssignments");

            migrationBuilder.RenameTable(
                name: "module_permissions",
                newName: "ModulePermissions");

            migrationBuilder.RenameTable(
                name: "expense_categories",
                newName: "ExpenseCategories");

            migrationBuilder.RenameIndex(
                name: "IX_project_milestones_ProjectId",
                table: "ProjectMilestones",
                newName: "IX_ProjectMilestones_ProjectId");

            migrationBuilder.RenameIndex(
                name: "IX_project_assignments_UserId",
                table: "ProjectAssignments",
                newName: "IX_ProjectAssignments_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_project_assignments_ProjectId",
                table: "ProjectAssignments",
                newName: "IX_ProjectAssignments_ProjectId");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Projects",
                type: "integer",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(24)",
                oldMaxLength: 24);

            migrationBuilder.AlterColumn<string>(
                name: "ProjectCode",
                table: "Projects",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Projects",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(160)",
                oldMaxLength: 160);

            migrationBuilder.AlterColumn<string>(
                name: "Location",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CompletionPercent",
                table: "Projects",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(5,2)",
                oldPrecision: 5,
                oldScale: 2);

            migrationBuilder.AlterColumn<string>(
                name: "ClientName",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(160)",
                oldMaxLength: 160,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ClientEmail",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(160)",
                oldMaxLength: 160,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ClientContactPhone",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "ApprovedBudget",
                table: "Projects",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "Projects",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(400)",
                oldMaxLength: 400,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "WeightPercent",
                table: "ProjectMilestones",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(5,2)",
                oldPrecision: 5,
                oldScale: 2);

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "ProjectMilestones",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ProjectMilestones",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CompletionPercent",
                table: "ProjectMilestones",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(5,2)",
                oldPrecision: 5,
                oldScale: 2);

            migrationBuilder.AlterColumn<int>(
                name: "Role",
                table: "ModulePermissions",
                type: "integer",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<string>(
                name: "ModuleKey",
                table: "ModulePermissions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ExpenseCategories",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ExpenseCategories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300,
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Projects",
                table: "Projects",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ProjectMilestones",
                table: "ProjectMilestones",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ProjectAssignments",
                table: "ProjectAssignments",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ModulePermissions",
                table: "ModulePermissions",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ExpenseCategories",
                table: "ExpenseCategories",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectAssignments_Projects_ProjectId",
                table: "ProjectAssignments",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectAssignments_users_UserId",
                table: "ProjectAssignments",
                column: "UserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMilestones_Projects_ProjectId",
                table: "ProjectMilestones",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_sites_Projects_ProjectId",
                table: "sites",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id");
        }
    }
}
