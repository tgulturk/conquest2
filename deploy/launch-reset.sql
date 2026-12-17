-- Puts every village back to its starting state for the launch.
--
-- Run it once, in psql, shortly before the launch, with the game closed (Launch__At in the future)
-- and a backup taken (deploy/backup.sh):
--
--   psql "$DATABASE_URL" -v launch_at="'2026-12-17 10:00:00+03'" -f deploy/launch-reset.sql
--
-- It stops before the commit. Read the checks at the end, then type COMMIT; or ROLLBACK;.
--
-- What it does:
--   * Player villages: starting resources, loyalty, buildings and no troops or research. Their
--     production, loyalty and construction clocks start at the launch time, so that nothing
--     builds up before it.
--   * A player left with several villages (conquered ones) keeps the oldest; the rest are deleted.
--   * Bandit villages are kept as they are, except that their resources and clocks are reset too.
--   * Everything under way (orders, marches, trades, stationed troops) and all reports are deleted.
--   * Accounts, profiles, clans, messages and feedback are kept.

\set ON_ERROR_STOP on
begin;

-- Orders, marches and trades are all in GameEvents; stationed troops and offers point at villages.
delete from "GameEvents";
delete from "Stationed";
delete from "TradeOffers";
delete from "BattleReports";
delete from "TradeReports";
delete from "WarehouseNotices";
delete from "News";
delete from "OutboxPushes";

-- Conquered villages: keep each player's oldest.
delete from "Villages" v
where v."OwnerId" is not null
  and v."Id" <> (
    select o."Id" from "Villages" o
    where o."OwnerId" = v."OwnerId"
    order by o."CreatedAt", o."Id"
    limit 1);

update "Villages"
set "Wood" = 750, "Clay" = 750, "Iron" = 750,
    "Loyalty" = 100,
    "LoyaltyChangedAt" = :launch_at,
    "ResourcesUpdatedAt" = :launch_at,
    "Units" = '{0,0,0,0,0,0,0,0,0}',
    "Researched" = '{}'
where "OwnerId" is not null;

-- Buildings 1-7 start at level 1, the rest at 0 (game-data.json).
update "VillageBuilding" b
set "Level" = case when b."BuildingId" <= 7 then 1 else 0 end
from "Villages" v
where v."Id" = b."VillageId" and v."OwnerId" is not null;

-- Bandits keep their buildings and get fresh stores and clocks.
update "Villages"
set "Wood" = 800, "Clay" = 800, "Iron" = 800,
    "Loyalty" = 100,
    "LoyaltyChangedAt" = :launch_at,
    "ResourcesUpdatedAt" = :launch_at,
    "Units" = '{0,0,0,0,0,0,0,0,0}'
where "OwnerId" is null;

-- Checks. All three must read as described before committing.
select count(*) as players_without_village
from "AspNetUsers" u
where not exists (select 1 from "Villages" v where v."OwnerId" = u."Id");   -- expect 0

select count(*) as villages_not_reset
from "Villages"
where "ResourcesUpdatedAt" <> :launch_at or "LoyaltyChangedAt" <> :launch_at;   -- expect 0

select count(*) as events_left from "GameEvents";   -- expect 0

-- COMMIT;   (or ROLLBACK;)
