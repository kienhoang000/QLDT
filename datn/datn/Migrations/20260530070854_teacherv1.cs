using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace datn.Migrations
{
    /// <inheritdoc />
    public partial class teacherv1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SubjectId",
                table: "TeacherClass",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherClass_SubjectId",
                table: "TeacherClass",
                column: "SubjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherClass_Subjects_SubjectId",
                table: "TeacherClass",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "SubjectId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TeacherClass_Subjects_SubjectId",
                table: "TeacherClass");

            migrationBuilder.DropIndex(
                name: "IX_TeacherClass_SubjectId",
                table: "TeacherClass");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "TeacherClass");
        }
    }
}
