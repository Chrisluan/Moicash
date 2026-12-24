using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarCotacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cotacao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    ativo_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valor = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cotacao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_cotacao_ativo_tenant_id_ativo_id",
                        columns: x => new { x.tenant_id, x.ativo_id },
                        principalTable: "ativo",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cotacao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_cotacao_tenant_id_ativo_id_data",
                table: "cotacao",
                columns: new[] { "tenant_id", "ativo_id", "data" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cotacao_tenant_id_rev",
                table: "cotacao",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cotacao");
        }
    }
}
