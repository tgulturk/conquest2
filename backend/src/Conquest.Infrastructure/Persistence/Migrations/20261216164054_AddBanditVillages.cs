using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBanditVillages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Data only. Does nothing in a database without player villages.
            migrationBuilder.Sql(
                """
                -- Puts one bandit village (about 200-300 points) on the free clearing nearest to each player village,
                -- for as long as free clearings last.
                do $$
                declare
                  slots int[] := '{{31,3},{4,4},{11,4},{19,4},{38,4},{45,4},{7,13},{43,13},{16,17},{30,18},{37,23},{24,24},{4,26},{12,30},{33,31},{24,37},{44,37},{4,45},{16,45},{23,45},{31,45},{37,45},{45,45}}';
                  v record;
                  cx int;
                  cy int;
                  new_id uuid;
                  mines int;
                begin
                  for v in select "WorldId", "X", "Y" from "Villages" where "OwnerId" is not null order by "CreatedAt" loop
                    select slots[i][1], slots[i][2] into cx, cy
                    from generate_subscripts(slots, 1) i
                    where not exists (
                      select 1 from "Villages" t
                      where t."WorldId" = v."WorldId" and t."X" = slots[i][1] and t."Y" = slots[i][2])
                    order by (slots[i][1] - v."X") ^ 2 + (slots[i][2] - v."Y") ^ 2
                    limit 1;

                    exit when not found;

                    new_id := gen_random_uuid();
                    insert into "Villages"
                      ("Id", "WorldId", "Name", "X", "Y", "Loyalty", "Wood", "Clay", "Iron",
                       "ResourcesUpdatedAt", "CreatedAt", "LoyaltyChangedAt", "Units", "Researched")
                    values
                      (new_id, v."WorldId", 'Haydut Köyü', cx, cy, 100, 800, 800, 800,
                       now(), now(), now(), '{0,0,0,0,0,0,0,0,0}', '{}');

                    mines := 4 + floor(random() * 3);
                    insert into "VillageBuilding" ("VillageId", "BuildingId", "Level")
                    select new_id, b,
                      case b when 1 then 3 when 2 then mines when 3 then mines when 4 then mines
                             when 5 then 4 when 6 then 1 when 7 then 5 when 11 then 1 when 15 then 1 else 0 end
                    from generate_series(1, 15) b;
                  end loop;
                end $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The villages are part of the game once added; players may hold them by now.
        }
    }
}
