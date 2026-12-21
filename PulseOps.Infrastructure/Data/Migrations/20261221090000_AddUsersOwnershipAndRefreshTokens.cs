using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PulseOps.Infrastructure.Data;

#nullable disable
namespace PulseOps.Infrastructure.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221090000_AddUsersOwnershipAndRefreshTokens")]
public sealed class AddUsersOwnershipAndRefreshTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>("OwnerUserId", "Projects", type: "uuid", nullable: true);
        migrationBuilder.CreateTable("Users", table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            Email = table.Column<string>(type: "text", nullable: false),
            PasswordHash = table.Column<string>(type: "text", nullable: false),
            CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_Users", x => x.Id));
        migrationBuilder.CreateTable("RefreshTokens", table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            UserId = table.Column<Guid>(type: "uuid", nullable: false),
            TokenHash = table.Column<string>(type: "text", nullable: false),
            CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            ReplacedByTokenHash = table.Column<string>(type: "text", nullable: true)
        }, constraints: table => { table.PrimaryKey("PK_RefreshTokens", x => x.Id); table.ForeignKey("FK_RefreshTokens_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade); });
        migrationBuilder.CreateTable("ProjectOwnershipAudits", table => new
        {
            Id = table.Column<Guid>(type: "uuid", nullable: false),
            ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
            UserId = table.Column<Guid>(type: "uuid", nullable: false),
            AssignedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            Actor = table.Column<string>(type: "text", nullable: false)
        }, constraints: table => { table.PrimaryKey("PK_ProjectOwnershipAudits", x => x.Id); table.ForeignKey("FK_ProjectOwnershipAudits_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Restrict); });
        migrationBuilder.CreateIndex("IX_Projects_OwnerUserId", "Projects", "OwnerUserId");
        migrationBuilder.AddForeignKey("FK_Projects_Users_OwnerUserId", "Projects", "OwnerUserId", "Users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.CreateIndex("IX_Users_Email", "Users", "Email", unique: true);
        migrationBuilder.CreateIndex("IX_RefreshTokens_TokenHash", "RefreshTokens", "TokenHash", unique: true);
        migrationBuilder.CreateIndex("IX_RefreshTokens_UserId", "RefreshTokens", "UserId");
        migrationBuilder.CreateIndex("IX_ProjectOwnershipAudits_ProjectId", "ProjectOwnershipAudits", "ProjectId");
        migrationBuilder.CreateIndex("IX_ProjectOwnershipAudits_UserId", "ProjectOwnershipAudits", "UserId");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Projects_Users_OwnerUserId", "Projects");
        migrationBuilder.DropTable("ProjectOwnershipAudits");
        migrationBuilder.DropTable("RefreshTokens");
        migrationBuilder.DropTable("Users");
        migrationBuilder.DropIndex("IX_Projects_OwnerUserId", "Projects");
        migrationBuilder.DropColumn("OwnerUserId", "Projects");
    }
}
