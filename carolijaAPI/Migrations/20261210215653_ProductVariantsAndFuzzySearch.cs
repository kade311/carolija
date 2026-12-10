using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace carolijaAPI.Migrations
{
    /// <inheritdoc />
    public partial class ProductVariantsAndFuzzySearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Pretraga koja oprašta greške (trigram sličnost) + indeks nad nazivom proizvoda.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS \"IX_Products_ProductName_trgm\" ON \"Products\" USING gin (lower(\"ProductName\") gin_trgm_ops);");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_CartID_ProductID",
                table: "CartItems");

            migrationBuilder.AddColumn<int>(
                name: "VariantID",
                table: "OrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VariantName",
                table: "OrderItems",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VariantID",
                table: "CartItems",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductVariants",
                columns: table => new
                {
                    ProductVariantID = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductID = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    StockQuantity = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductVariants", x => x.ProductVariantID);
                    table.CheckConstraint("CK_ProductVariants_Price_Positive", "\"Price\" > 0");
                    table.CheckConstraint("CK_ProductVariants_Stock_NonNegative", "\"StockQuantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_ProductVariants_Products_ProductID",
                        column: x => x.ProductID,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_VariantID",
                table: "OrderItems",
                column: "VariantID");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_CartID_ProductID_VariantID",
                table: "CartItems",
                columns: new[] { "CartID", "ProductID", "VariantID" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_VariantID",
                table: "CartItems",
                column: "VariantID");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ProductID_SortOrder",
                table: "ProductVariants",
                columns: new[] { "ProductID", "SortOrder" });

            migrationBuilder.AddForeignKey(
                name: "FK_CartItems_ProductVariants_VariantID",
                table: "CartItems",
                column: "VariantID",
                principalTable: "ProductVariants",
                principalColumn: "ProductVariantID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_ProductVariants_VariantID",
                table: "OrderItems",
                column: "VariantID",
                principalTable: "ProductVariants",
                principalColumn: "ProductVariantID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Products_ProductName_trgm\";");

            migrationBuilder.DropForeignKey(
                name: "FK_CartItems_ProductVariants_VariantID",
                table: "CartItems");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_ProductVariants_VariantID",
                table: "OrderItems");

            migrationBuilder.DropTable(
                name: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_VariantID",
                table: "OrderItems");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_CartID_ProductID_VariantID",
                table: "CartItems");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_VariantID",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "VariantID",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "VariantName",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "VariantID",
                table: "CartItems");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_CartID_ProductID",
                table: "CartItems",
                columns: new[] { "CartID", "ProductID" },
                unique: true);
        }
    }
}
