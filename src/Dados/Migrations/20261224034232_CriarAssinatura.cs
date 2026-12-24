using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarAssinatura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "assinatura",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    plano_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    vence_em = table.Column<DateOnly>(type: "date", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assinatura", x => x.tenant_id);
                    table.ForeignKey(
                        name: "FK_assinatura_plano_plano_id",
                        column: x => x.plano_id,
                        principalTable: "plano",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assinatura_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_assinatura_plano_id",
                table: "assinatura",
                column: "plano_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assinatura");
        }
    }
}
