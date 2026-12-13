using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blog.DAL.Migrations
{
    /// <inheritdoc />
    public partial class ClearPasswordHashes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Login moved to Keycloak (K7): nothing reads local password hashes anymore.
            // Not storing unused credentials limits what a database leak exposes.
            migrationBuilder.Sql("UPDATE Users SET PasswordHash = NULL WHERE PasswordHash IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Irreversible: the hashes are gone.
        }
    }
}
