using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarLancamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lancamento",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    conta_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    valor_centavos = table.Column<long>(type: "bigint", nullable: false),
                    data_prevista = table.Column<DateOnly>(type: "date", nullable: false),
                    data_efetiva = table.Column<DateOnly>(type: "date", nullable: true),
                    data_competencia = table.Column<DateOnly>(type: "date", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    ordem = table.Column<int>(type: "int", nullable: false),
                    descricao = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    contato_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    forma_pagamento = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    observacao = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    confirmado_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    conciliado_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    estorno_de_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    estornado = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    recorrencia_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    seq = table.Column<int>(type: "int", nullable: true),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lancamento", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_lancamento_conta_tenant_id_conta_id",
                        columns: x => new { x.tenant_id, x.conta_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_contato_tenant_id_contato_id",
                        columns: x => new { x.tenant_id, x.contato_id },
                        principalTable: "contato",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_lancamento_tenant_id_estorno_de_id",
                        columns: x => new { x.tenant_id, x.estorno_de_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_recorrencia_tenant_id_recorrencia_id",
                        columns: x => new { x.tenant_id, x.recorrencia_id },
                        principalTable: "recorrencia",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_conta_id_data",
                table: "lancamento",
                columns: new[] { "tenant_id", "conta_id", "data" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_contato_id",
                table: "lancamento",
                columns: new[] { "tenant_id", "contato_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_data_ordem_id",
                table: "lancamento",
                columns: new[] { "tenant_id", "data", "ordem", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_estorno_de_id",
                table: "lancamento",
                columns: new[] { "tenant_id", "estorno_de_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_recorrencia_id_seq",
                table: "lancamento",
                columns: new[] { "tenant_id", "recorrencia_id", "seq" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tenant_id_rev",
                table: "lancamento",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lancamento");
        }
    }
}
