using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paramorph.Identity.Repositories.Migrations;

/// <inheritdoc />
public partial class AddCredits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "credit_accounts",
            schema: "identity",
            columns: table => new
            {
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                credits_granted = table.Column<int>(type: "integer", nullable: false),
                credits_used = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_credit_accounts", x => x.account_id);
                table.CheckConstraint("CK_credit_accounts_used", "credits_used BETWEEN 0 AND credits_granted");
                table.ForeignKey(
                    name: "FK_credit_accounts_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "identity",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "credit_uses",
            schema: "identity",
            columns: table => new
            {
                request_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                returned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_credit_uses", x => x.request_id);
                table.ForeignKey(
                    name: "FK_credit_uses_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "identity",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_credit_uses_account_id",
            schema: "identity",
            table: "credit_uses",
            column: "account_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "credit_accounts",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "credit_uses",
            schema: "identity");
    }
}
