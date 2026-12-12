using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// Idempotent upgrade for MySQL / MariaDB databases created by an earlier build of this version:
/// adds the Layout Master (parent) foreign key to every layout-owned table (children) where it is missing.
/// </summary>
public static class MySqlUpgrade
{
    public static void Run(AppDbContext db)
    {
        PlanColumns.EnsureMySql(db);
        foreach (var table in SqlServerUpgrade.LayoutTables)
        {
            var hasFk = db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = LOWER({0}) AND COLUMN_NAME = 'LayoutId' AND REFERENCED_TABLE_NAME IS NOT NULL",
                table).AsEnumerable().First() > 0;
            if (!hasFk)
                db.Database.ExecuteSqlRaw($"ALTER TABLE `{table}` ADD CONSTRAINT `FK_{table}_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `PropertyLayout` (`Id`)");
        }
        MappingUpgrade.Run(db);
    }
}
