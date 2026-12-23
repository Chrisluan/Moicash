using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarCartao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cartao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo_limite = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    limite_centavos = table.Column<long>(type: "bigint", nullable: true),
                    dia_vencimento = table.Column<int>(type: "int", nullable: false),
                    dias_fechamento = table.Column<int>(type: "int", nullable: false),
                    conta_pagamento_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    titular = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    adicionais = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    primeira_fatura = table.Column<DateOnly>(type: "date", nullable: false),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cartao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_cartao_conta_tenant_id_conta_pagamento_id",
                        columns: x => new { x.tenant_id, x.conta_pagamento_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cartao_conta_tenant_id_id",
                        columns: x => new { x.tenant_id, x.id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cartao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_cartao_tenant_id_conta_pagamento_id",
                table: "cartao",
                columns: new[] { "tenant_id", "conta_pagamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_cartao_tenant_id_rev",
                table: "cartao",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cartao");
        }
    }
}
