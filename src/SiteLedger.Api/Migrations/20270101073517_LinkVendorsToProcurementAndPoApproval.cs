using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class LinkVendorsToProcurementAndPoApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                table: "purchase_orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                table: "purchase_orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "QuotationId",
                table: "purchase_orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "purchase_orders",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VendorId",
                table: "purchase_orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_vendor_quotations_MaterialRequisitionId",
                table: "vendor_quotations",
                column: "MaterialRequisitionId");

            migrationBuilder.CreateIndex(
                name: "IX_vendor_quotations_SupportingDocumentId",
                table: "vendor_quotations",
                column: "SupportingDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_vendor_quotation_lines_MaterialId",
                table: "vendor_quotation_lines",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_vendor_invoices_GoodsReceiptNoteId",
                table: "vendor_invoices",
                column: "GoodsReceiptNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_vendor_invoices_PurchaseOrderId",
                table: "vendor_invoices",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_vendor_invoices_SupportingDocumentId",
                table: "vendor_invoices",
                column: "SupportingDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_CompanyId_VendorId",
                table: "purchase_orders",
                columns: new[] { "CompanyId", "VendorId" });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_QuotationId",
                table: "purchase_orders",
                column: "QuotationId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_VendorId",
                table: "purchase_orders",
                column: "VendorId");

            migrationBuilder.AddForeignKey(
                name: "FK_purchase_orders_vendor_quotations_QuotationId",
                table: "purchase_orders",
                column: "QuotationId",
                principalTable: "vendor_quotations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_purchase_orders_vendors_VendorId",
                table: "purchase_orders",
                column: "VendorId",
                principalTable: "vendors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_invoices_goods_receipt_notes_GoodsReceiptNoteId",
                table: "vendor_invoices",
                column: "GoodsReceiptNoteId",
                principalTable: "goods_receipt_notes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_invoices_purchase_orders_PurchaseOrderId",
                table: "vendor_invoices",
                column: "PurchaseOrderId",
                principalTable: "purchase_orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_invoices_site_documents_SupportingDocumentId",
                table: "vendor_invoices",
                column: "SupportingDocumentId",
                principalTable: "site_documents",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_quotation_lines_materials_MaterialId",
                table: "vendor_quotation_lines",
                column: "MaterialId",
                principalTable: "materials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_quotations_material_requisitions_MaterialRequisition~",
                table: "vendor_quotations",
                column: "MaterialRequisitionId",
                principalTable: "material_requisitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_vendor_quotations_site_documents_SupportingDocumentId",
                table: "vendor_quotations",
                column: "SupportingDocumentId",
                principalTable: "site_documents",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_purchase_orders_vendor_quotations_QuotationId",
                table: "purchase_orders");

            migrationBuilder.DropForeignKey(
                name: "FK_purchase_orders_vendors_VendorId",
                table: "purchase_orders");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_invoices_goods_receipt_notes_GoodsReceiptNoteId",
                table: "vendor_invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_invoices_purchase_orders_PurchaseOrderId",
                table: "vendor_invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_invoices_site_documents_SupportingDocumentId",
                table: "vendor_invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_quotation_lines_materials_MaterialId",
                table: "vendor_quotation_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_quotations_material_requisitions_MaterialRequisition~",
                table: "vendor_quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_vendor_quotations_site_documents_SupportingDocumentId",
                table: "vendor_quotations");

            migrationBuilder.DropIndex(
                name: "IX_vendor_quotations_MaterialRequisitionId",
                table: "vendor_quotations");

            migrationBuilder.DropIndex(
                name: "IX_vendor_quotations_SupportingDocumentId",
                table: "vendor_quotations");

            migrationBuilder.DropIndex(
                name: "IX_vendor_quotation_lines_MaterialId",
                table: "vendor_quotation_lines");

            migrationBuilder.DropIndex(
                name: "IX_vendor_invoices_GoodsReceiptNoteId",
                table: "vendor_invoices");

            migrationBuilder.DropIndex(
                name: "IX_vendor_invoices_PurchaseOrderId",
                table: "vendor_invoices");

            migrationBuilder.DropIndex(
                name: "IX_vendor_invoices_SupportingDocumentId",
                table: "vendor_invoices");

            migrationBuilder.DropIndex(
                name: "IX_purchase_orders_CompanyId_VendorId",
                table: "purchase_orders");

            migrationBuilder.DropIndex(
                name: "IX_purchase_orders_QuotationId",
                table: "purchase_orders");

            migrationBuilder.DropIndex(
                name: "IX_purchase_orders_VendorId",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "QuotationId",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "VendorId",
                table: "purchase_orders");
        }
    }
}
