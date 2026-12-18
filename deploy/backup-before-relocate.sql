-- Taşımadan ÖNCE çalıştır (servis durmadan önce de olur, çalıştır-bırak). Aynı veritabanında kopya şema açar.
-- Bu tam yedek DEĞİL: yalnızca taşımanın dokunduğu tablolar. Veritabanı bozulursa kurtarmaz.
create schema backup_20261218;
create table backup_20261218."Villages" as select * from public."Villages";
create table backup_20261218."VillageBuilding" as select * from public."VillageBuilding";
create table backup_20261218."GameEvents" as select * from public."GameEvents";
create table backup_20261218."Stationed" as select * from public."Stationed";
create table backup_20261218."Worlds" as select * from public."Worlds";
-- Dışarıdan (API) erişilmesin.
revoke all on schema backup_20261218 from anon, authenticated;
alter default privileges in schema backup_20261218 revoke all on tables from anon, authenticated;
select 'Villages' t, count(*) from backup_20261218."Villages" union all
select 'VillageBuilding', count(*) from backup_20261218."VillageBuilding" union all
select 'GameEvents', count(*) from backup_20261218."GameEvents" union all
select 'Stationed', count(*) from backup_20261218."Stationed" union all
select 'Worlds', count(*) from backup_20261218."Worlds";
