using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Folego.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Notificacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InscricoesPush",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: false),
                    P256dh = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Auth = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UltimoEnvioEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FalhasSeguidas = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InscricoesPush", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InscricoesPush_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LembretesEnviados",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Janela = table.Column<int>(type: "int", nullable: false),
                    EnviadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LembretesEnviados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LembretesEnviados_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PreferenciasLembretes",
                columns: table => new
                {
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Agua = table.Column<bool>(type: "bit", nullable: false),
                    AguaInicio = table.Column<TimeOnly>(type: "time", nullable: false),
                    AguaFim = table.Column<TimeOnly>(type: "time", nullable: false),
                    AguaIntervaloHoras = table.Column<int>(type: "int", nullable: false),
                    Treino = table.Column<bool>(type: "bit", nullable: false),
                    TreinoHorario = table.Column<TimeOnly>(type: "time", nullable: false),
                    Checkin = table.Column<bool>(type: "bit", nullable: false),
                    CheckinDia = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CheckinHorario = table.Column<TimeOnly>(type: "time", nullable: false),
                    AtualizadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreferenciasLembretes", x => x.UsuarioId);
                    table.ForeignKey(
                        name: "FK_PreferenciasLembretes_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InscricoesPush_Endpoint",
                table: "InscricoesPush",
                column: "Endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InscricoesPush_UsuarioId",
                table: "InscricoesPush",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_LembretesEnviados_Data",
                table: "LembretesEnviados",
                column: "Data");

            migrationBuilder.CreateIndex(
                name: "IX_LembretesEnviados_UsuarioId_Tipo_Data_Janela",
                table: "LembretesEnviados",
                columns: new[] { "UsuarioId", "Tipo", "Data", "Janela" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InscricoesPush");

            migrationBuilder.DropTable(
                name: "LembretesEnviados");

            migrationBuilder.DropTable(
                name: "PreferenciasLembretes");
        }
    }
}
