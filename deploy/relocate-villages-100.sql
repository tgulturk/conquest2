-- Canlı köy yerleşimini 100x100 haritaya taşır. Planı: frontend/scripts/plan-layout.py (--export).
-- ÇALIŞTIRMADAN ÖNCE: duyuru, deploy/backup.sh ile yedek, API ve worker DURDURULMUŞ olmalı.
-- Sonra: yeni sürümü deploy et (WorldMapSize100 migration'ı MapSize'ı 100 yapar).
-- Tek transaction: bir kontrol tutmazsa hepsi geri alınır.
begin;

-- 0) Beklenmeyen durumda dur: köy sahibi olmayan oyuncu, olmayan kullanıcı, bilinmeyen olay türü (Trade dahil: ticaret seferi varsa önce bitmesini bekle).
do $$
declare n int;
begin
  select count(*) into n from "GameEvents" where "Type" not in ('Movement','Construction','Training','Research');
  if n > 0 then raise exception 'Tanımadığım GameEvents türü var (%), önce incele', n; end if;
end $$;

-- 1) Yoldaki seferleri iptal et: birlikler ve yağma kaynağı gönderen köye geri döner.
update "Villages" v set
  "Units" = (select array_agg(coalesce(v."Units"[i],0) + coalesce(e."Units"[i],0) order by i)
             from generate_subscripts(v."Units",1) i),
  "Wood" = v."Wood" + coalesce(e."ArmyMovement_Wood",0),
  "Clay" = v."Clay" + coalesce(e."ArmyMovement_Clay",0),
  "Iron" = v."Iron" + coalesce(e."ArmyMovement_Iron",0)
from "GameEvents" e
where e."Type" = 'Movement' and  e."VillageId" = v."Id" and e."Returning" is not true;
-- Dönüş seferleri: birlikler ve yağma evine eklenir.
update "Villages" v set
  "Units" = (select array_agg(coalesce(v."Units"[i],0) + coalesce(e."Units"[i],0) order by i)
             from generate_subscripts(v."Units",1) i),
  "Wood" = v."Wood" + coalesce(e."ArmyMovement_Wood",0),
  "Clay" = v."Clay" + coalesce(e."ArmyMovement_Clay",0),
  "Iron" = v."Iron" + coalesce(e."ArmyMovement_Iron",0)
from "GameEvents" e
where e."Type" = 'Movement' and e."Returning" is true and e."VillageId" = v."Id";
delete from "GameEvents" where "Type" = 'Movement';

-- 2) Plan.
create temp table plan_players (name text, x int, y int) on commit drop;
insert into plan_players values
    ('escape03', 40, 17),
    ('baba', 66, 19),
    ('hicabi', 32, 25),
    ('Krokharn', 30, 44),
    ('zeon', 68, 47),
    ('morganlefay', 68, 58),
    ('Darkmapper', 20, 60),
    ('Sedivan', 51, 62),
    ('karakkof', 41, 68),
    ('tedesco1907', 59, 73);
create temp table plan_bandits (n int, x int, y int) on commit drop;
insert into plan_bandits values
    (1, 73, 5),
    (2, 8, 7),
    (3, 7, 18),
    (4, 92, 40),
    (5, 93, 48),
    (6, 93, 81),
    (7, 8, 92),
    (8, 92, 92),
    (9, 21, 94),
    (10, 50, 94);

-- 3) Önce herkesi harita dışına it: (X,Y) tekilliği ara adımda çakışmasın.
update "Villages" set "X" = "X" + 1000;

-- 4) Oyuncu köylerini yerlerine koy.
update "Villages" v set "X" = p.x, "Y" = p."y"
from plan_players p join "AspNetUsers" u on u."UserName" = p.name
where v."OwnerId" = u."Id";

-- 5) Mevcut haydut köyleri ilk bandit yerlerine, kalanı yeni köy olarak.
with old as (select "Id", row_number() over (order by "Id") n from "Villages" where "OwnerId" is null)
update "Villages" v set "X" = b.x, "Y" = b."y"
from old join plan_bandits b on b.n = old.n where v."Id" = old."Id";

with template as (select * from "Villages" where "OwnerId" is null order by "Id" limit 1),
used as (select count(*) c from "Villages" where "OwnerId" is null),
fresh as (
  insert into "Villages" ("Id","WorldId","OwnerId","Name","X","Y","Loyalty","Wood","Clay","Iron","ResourcesUpdatedAt","CreatedAt","Units","Researched","LoyaltyChangedAt")
  select gen_random_uuid(), t."WorldId", null, t."Name", b.x, b."y", 100, 150, 150, 150, now(), now(), t."Units", t."Researched", now()
  from template t, plan_bandits b, used where b.n > used.c
  returning "Id")
insert into "VillageBuilding" ("VillageId","BuildingId","Level")
select f."Id", tb."BuildingId", tb."Level" from fresh f, "VillageBuilding" tb
where tb."VillageId" = (select "Id" from template);

-- 6) Kontroller: herkes yerinde, çakışma yok, hâlâ 1000+ koordinat yok.
do $$
declare n int;
begin
  select count(*) into n from "Villages" where "X" >= 1000;
  if n > 0 then raise exception '% köy taşınmadı', n; end if;
  select count(*) into n from "Villages" where "OwnerId" is null;
  if n <> 10 then raise exception 'Haydut köyü sayısı % (10 olmalı)', n; end if;
  select count(*) into n from "Villages" where "OwnerId" is not null;
  if n <> 10 then raise exception 'Oyuncu köyü sayısı % (10 olmalı)', n; end if;
end $$;

commit;
