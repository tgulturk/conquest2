-- Taşımayı geri alır. Yedek şeması: backup_20261218 (backup-before-relocate.sql).
-- Servis DURMUŞ olmalı. Tek transaction.
-- BÖLÜM A her durumda: köy koordinatları eski yerine, taşımayla eklenen haydut köyleri silinir, MapSize yedekten.
-- BÖLÜM B yalnız oyun yeniden AÇILMADAN geri alıyorsan: iptal edilen seferler, birlikler ve kaynaklar da eski haline döner.
--          Oyun açıldıysa B'yi ÇALIŞTIRMA, oyuncuların o sırada yaptıkları silinir.
begin;

-- A1) Taşımayla eklenen haydut köyleri (yedekte olmayanlar). Oyun açıldıktan sonra saldırı görmüşlerse önce bak.
delete from public."GameEvents" where "VillageId" in (select "Id" from public."Villages" where "Id" not in (select "Id" from backup_20261218."Villages"));
delete from public."Stationed" where "HomeVillageId" in (select "Id" from public."Villages" where "Id" not in (select "Id" from backup_20261218."Villages"))
   or "HostVillageId" in (select "Id" from public."Villages" where "Id" not in (select "Id" from backup_20261218."Villages"));
delete from public."VillageBuilding" where "VillageId" not in (select "Id" from backup_20261218."Villages");
delete from public."Villages" where "Id" not in (select "Id" from backup_20261218."Villages");

-- A2) Koordinatlar: önce dışarı it (tekillik), sonra yedekten yaz.
update public."Villages" set "X" = "X" + 1000;
update public."Villages" v set "X" = b."X", "Y" = b."Y" from backup_20261218."Villages" b where b."Id" = v."Id";

-- A3) Harita boyutu: eski kod 50 bekler.
update public."Worlds" w set "MapSize" = b."MapSize" from backup_20261218."Worlds" b where b."Id" = w."Id";

-- BÖLÜM B (yalnız oyun açılmadan önce): kaldırmak için başındaki -- işaretlerini sil.
-- update public."Villages" v set "Units" = b."Units", "Wood" = b."Wood", "Clay" = b."Clay", "Iron" = b."Iron"
--   from backup_20261218."Villages" b where b."Id" = v."Id";
-- insert into public."GameEvents" select * from backup_20261218."GameEvents" b where b."Type" = 'Movement' and not exists (select 1 from public."GameEvents" e where e."Id" = b."Id");

do $$
declare n int;
begin
  select count(*) into n from public."Villages" where "X" >= 1000;
  if n > 0 then raise exception '% köy geri alınmadı', n; end if;
  select count(*) into n from public."Villages";
  if n <> (select count(*) from backup_20261218."Villages") then raise exception 'Köy sayısı yedekle uyuşmuyor'; end if;
end $$;
commit;
