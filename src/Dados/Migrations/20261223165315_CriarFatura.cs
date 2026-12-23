using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarFatura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fatura",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    conta_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    competencia = table.Column<DateOnly>(type: "date", nullable: false),
                    fechamento = table.Column<DateOnly>(type: "date", nullable: false),
                    vencimento = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    total_centavos = table.Column<long>(type: "bigint", nullable: true),
                    competencia_ativa = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true, computedColumnSql: "IF(excluido_em IS NULL, CONCAT(HEX(conta_id), ':', competencia), NULL)", stored: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fatura", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_fatura_cartao_tenant_id_conta_id",
                        columns: x => new { x.tenant_id, x.conta_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_fatura_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_fatura_tenant_id_competencia_ativa",
                table: "fatura",
                columns: new[] { "tenant_id", "competencia_ativa" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_fatura_tenant_id_conta_id",
                table: "fatura",
                columns: new[] { "tenant_id", "conta_id" });

            migrationBuilder.CreateIndex(
                name: "IX_fatura_tenant_id_rev",
                table: "fatura",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fatura");
        }
    }
}
