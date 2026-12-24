using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarOperacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "operacao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    ativo_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    quantidade = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    valor_centavos = table.Column<long>(type: "bigint", nullable: false),
                    custos_centavos = table.Column<long>(type: "bigint", nullable: false),
                    imposto_retido_centavos = table.Column<long>(type: "bigint", nullable: false),
                    cambio = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    instituicao = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operacao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_operacao_ativo_tenant_id_ativo_id",
                        columns: x => new { x.tenant_id, x.ativo_id },
                        principalTable: "ativo",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_operacao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_operacao_tenant_id_ativo_id",
                table: "operacao",
                columns: new[] { "tenant_id", "ativo_id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacao_tenant_id_data_id",
                table: "operacao",
                columns: new[] { "tenant_id", "data", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacao_tenant_id_rev",
                table: "operacao",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "operacao");
        }
    }
}
