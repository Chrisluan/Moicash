using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarProposta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proposta",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    numero = table.Column<int>(type: "int", nullable: false),
                    titulo = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contato_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valida_ate = table.Column<DateOnly>(type: "date", nullable: true),
                    itens = table.Column<string>(type: "mediumtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    desconto_centavos = table.Column<long>(type: "bigint", nullable: false),
                    total_centavos = table.Column<long>(type: "bigint", nullable: false),
                    observacao = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    situacao = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    vendida_em = table.Column<DateOnly>(type: "date", nullable: true),
                    lancamento_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposta", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_proposta_contato_tenant_id_contato_id",
                        columns: x => new { x.tenant_id, x.contato_id },
                        principalTable: "contato",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposta_lancamento_tenant_id_lancamento_id",
                        columns: x => new { x.tenant_id, x.lancamento_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposta_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_proposta_tenant_id_contato_id",
                table: "proposta",
                columns: new[] { "tenant_id", "contato_id" });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_tenant_id_lancamento_id",
                table: "proposta",
                columns: new[] { "tenant_id", "lancamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_tenant_id_numero",
                table: "proposta",
                columns: new[] { "tenant_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proposta_tenant_id_rev",
                table: "proposta",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposta");
        }
    }
}
