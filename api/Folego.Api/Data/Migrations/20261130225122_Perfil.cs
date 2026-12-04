using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Folego.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Perfil : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Perfis",
                columns: table => new
                {
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    DataNascimento = table.Column<DateOnly>(type: "date", nullable: false),
                    Sexo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AlturaCm = table.Column<int>(type: "int", nullable: false),
                    PesoKg = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: false),
                    PesoMetaKg = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                    NivelAtividade = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Objetivo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DiasAcademiaPorSemana = table.Column<int>(type: "int", nullable: false),
                    Vegetariano = table.Column<bool>(type: "bit", nullable: false),
                    Vegano = table.Column<bool>(type: "bit", nullable: false),
                    SemLactose = table.Column<bool>(type: "bit", nullable: false),
                    SemGluten = table.Column<bool>(type: "bit", nullable: false),
                    Alergias = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GestanteOuAmamentando = table.Column<bool>(type: "bit", nullable: false),
                    CondicaoSaudeDieta = table.Column<bool>(type: "bit", nullable: false),
                    HistoricoTranstornoAlimentar = table.Column<bool>(type: "bit", nullable: false),
                    AtualizadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Perfis", x => x.UsuarioId);
                    table.ForeignKey(
                        name: "FK_Perfis_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Perfis");
        }
    }
}
