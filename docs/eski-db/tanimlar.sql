-- TABLOLAR: tablo.kolon tip [null] [identity] [default] [computed]
AskerIslem.islemID int  identity
AskerIslem.vID int null
AskerIslem.uID int null
AskerIslem.sayi int null
AskerIslem.kil int null
AskerIslem.odun int null
AskerIslem.demir int null
AskerIslem.sdate datetime null
AskerIslem.enddate datetime null
AskerIslem.btime int null
BinaIslem.islemID int  identity
BinaIslem.vID int null
BinaIslem.bID int null
BinaIslem.islem int null
BinaIslem.kil int null
BinaIslem.odun int null
BinaIslem.demir int null
BinaIslem.endtime datetime null
BinaIslem.isActive bit null
BinaIslem.btime time null
BuildingPoints.bID int
BuildingPoints.bLevel int null
BuildingPoints.Point int null
BuildingPrices.bID int
BuildingPrices.bLevel int null
BuildingPrices.rID int null
BuildingPrices.Price int null
BuildingRequirement.bID int
BuildingRequirement.RequireID int
BuildingRequirement.RequireLevel int
Buildings.bID int  identity
Buildings.bName nvarchar
BuildTime.bID int
BuildTime.bLevel int null
BuildTime.time time null
Coordinates.cID int  identity
Coordinates.vX int null
Coordinates.vY int null
LoginLog.uID int
LoginLog.ipAdress nvarchar null
LoginLog.loginDate datetime null
LoyaltyDate.LoyaltyDate datetime
MarketIslem.islemID int  identity
MarketIslem.vID int null
MarketIslem.gvID int null
MarketIslem.kil int null
MarketIslem.odun int null
MarketIslem.demir int null
MarketIslem.mCount int null
MarketIslem.gtime datetime null
MarketIslem.rtime datetime null
MarketIslem.issended bit null
MarketIslem.stime datetime null
MarketMerchants.bLevel int
MarketMerchants.Merchants int
MarketRapor.reportID int  identity
MarketRapor.sendervID int null
MarketRapor.gettervID int null
MarketRapor.odun int null
MarketRapor.kil int null
MarketRapor.demir int null
MarketRapor.senddate datetime null
MarketRapor.issenddelete int null
MarketRapor.isgetdelete int null
MarketRapor.isread int null
Messages.mID int  identity
Messages.senderID int
Messages.getterID int
Messages.subject nvarchar null
Messages.message varchar null
Messages.senddate datetime null
Messages.issenddelete int null
Messages.isgetdelete int null
Messages.isread int null
Messages.ispermdelete int null
News.newsID int  identity
News.newsDate date null
News.news nvarchar null
Population.bLevel int
Population.Population int
RaporOrdu.reportID int null
RaporOrdu.uID int null
RaporOrdu.sCount int null
RaporOrdu.skCount int null
RaporOrdu.dCount int null
RaporOrdu.dkCount int null
ResourceCapacity.bLevel int
ResourceCapacity.Capacity int
ResourceIncrement.bLevel int
ResourceIncrement.Increment float
Resources.rID int  identity
Resources.rName nvarchar
SaldiriIslem.islemID int  identity
SaldiriIslem.vID int null
SaldiriIslem.gvID int null
SaldiriIslem.stime datetime null
SaldiriIslem.gtime datetime null
SaldiriIslem.rtime datetime null
SaldiriIslem.kil int null
SaldiriIslem.odun int null
SaldiriIslem.demir int null
SaldiriIslem.issended int null
SaldiriOrdu.islemID int null
SaldiriOrdu.uID int null
SaldiriOrdu.uCount int null
SaldiriRapor.reportID int  identity
SaldiriRapor.vID int null
SaldiriRapor.gvID int null
SaldiriRapor.kil int null
SaldiriRapor.odun int null
SaldiriRapor.demir int null
SaldiriRapor.issenddelete int null
SaldiriRapor.isgetdelete int null
SaldiriRapor.issendread int null
SaldiriRapor.isgetread int null
SaldiriRapor.date datetime null
SaldiriRapor.winner int null
SaldiriRapor.walllevel int null
SaldiriRapor.wkil int null
SaldiriRapor.wodun int null
SaldiriRapor.wdemir int null
SaldiriRapor.isscouted int null
SaldiriRapor.ismisyoner int null
SaldiriRapor.misyonerred int null
SaldiriRapor.oldLoyalty int null
SaldiriRapor.vUID int null
SaldiriRapor.gvUID int null
SaldiriRapor.sans float null
sysdiagrams.name nvarchar null
sysdiagrams.principal_id int null
sysdiagrams.diagram_id int null
sysdiagrams.version int null
sysdiagrams.definition varbinary null
TimeReduce.bID int
TimeReduce.bLevel int
TimeReduce.TimeReduce int
UnitRequirement.uID int
UnitRequirement.bID int
UnitRequirement.bLevel int
Units.uID int  identity
Units.uName nvarchar
Units.u1price int
Units.u2price int
Units.u3price int
Units.uPopulation int
Units.uAttack int
Units.uGDefense int
Units.uCDefense int
Units.uSpeed int
Units.uCarry int
Units.uTime int
Users.userID int  identity
Users.userName nvarchar
Users.password nvarchar
Users.userType smallint
Users.userMail nvarchar
VillageBuildings.vID int
VillageBuildings.bID int
VillageBuildings.bLevel int
VillageBuildings.buildable bit null
VillageMerchants.vID int null
VillageMerchants.mCount int null
VillageMerchants.omCount int null
VillageResources.vID int
VillageResources.rID int
VillageResources.rCount float
Villages.vID int  identity
Villages.uID int
Villages.vName nvarchar
Villages.vPoint int
Villages.vX int
Villages.vY int
Villages.vPopulation int
Villages.Loyalty int
VillageUnits.vID int
VillageUnits.uID int
VillageUnits.uCount int
VillageUnits.ouCount int null
WallDefense.bLevel int
WallDefense.wDefense int

-- ===== SQL_SCALAR_FUNCTION AdjustTime
CREATE FUNCTION dbo.AdjustTime
(
    @InputTime TIME(7),
    @Multiplier FLOAT
)
RETURNS TIME(7)
AS
BEGIN
    DECLARE @AdjustedTime TIME(7);

    SET @AdjustedTime = CAST(DATEADD(SECOND, 
                                DATEDIFF(SECOND, '00:00:00', @InputTime) * @Multiplier, 
                                '00:00:00') AS TIME(7));

    RETURN @AdjustedTime;
END;
GO

-- ===== SQL_SCALAR_FUNCTION fn_diagramobjects

	CREATE FUNCTION dbo.fn_diagramobjects() 
	RETURNS int
	WITH EXECUTE AS N'dbo'
	AS
	BEGIN
		declare @id_upgraddiagrams		int
		declare @id_sysdiagrams			int
		declare @id_helpdiagrams		int
		declare @id_helpdiagramdefinition	int
		declare @id_creatediagram	int
		declare @id_renamediagram	int
		declare @id_alterdiagram 	int 
		declare @id_dropdiagram		int
		declare @InstalledObjects	int

		select @InstalledObjects = 0

		select 	@id_upgraddiagrams = object_id(N'dbo.sp_upgraddiagrams'),
			@id_sysdiagrams = object_id(N'dbo.sysdiagrams'),
			@id_helpdiagrams = object_id(N'dbo.sp_helpdiagrams'),
			@id_helpdiagramdefinition = object_id(N'dbo.sp_helpdiagramdefinition'),
			@id_creatediagram = object_id(N'dbo.sp_creatediagram'),
			@id_renamediagram = object_id(N'dbo.sp_renamediagram'),
			@id_alterdiagram = object_id(N'dbo.sp_alterdiagram'), 
			@id_dropdiagram = object_id(N'dbo.sp_dropdiagram')

		if @id_upgraddiagrams is not null
			select @InstalledObjects = @InstalledObjects + 1
		if @id_sysdiagrams is not null
			select @InstalledObjects = @InstalledObjects + 2
		if @id_helpdiagrams is not null
			select @InstalledObjects = @InstalledObjects + 4
		if @id_helpdiagramdefinition is not null
			select @InstalledObjects = @InstalledObjects + 8
		if @id_creatediagram is not null
			select @InstalledObjects = @InstalledObjects + 16
		if @id_renamediagram is not null
			select @InstalledObjects = @InstalledObjects + 32
		if @id_alterdiagram  is not null
			select @InstalledObjects = @InstalledObjects + 64
		if @id_dropdiagram is not null
			select @InstalledObjects = @InstalledObjects + 128
		
		return @InstalledObjects 
	END
	
GO

-- ===== SQL_STORED_PROCEDURE AddUser

-- =============================================
-- Author:		<Tunç Gültürk>
-- Create date: <04.03.2012>
-- Description:	<Kullanıcı Ekleme Prosedürü>
-- =============================================

CREATE PROCEDURE [dbo].[AddUser] (@userName nvarchar(50),@password nvarchar(50),@email nvarchar(50))
AS
BEGIN
	declare @userID int
	SET NOCOUNT ON;

	declare @x int,@y int
	Select top 1 @x=vX,@y=vY from Coordinates order by NEWID()
	begin tran tr1
	Delete from Coordinates where vX=@x and vY=@y
	
	INSERT INTO Users ([userName],[password],[userType],[userMail])
			VALUES (@userName,@password,0,@email)
	
	set @userID = (select userID from Users where userName=@userName)
	
	IF @userID is null GOTO PROBLEM
	
    INSERT INTO Villages ([uID],[vName],[vPoint],[vX],[vY],[vPopulation],[Loyalty])
     VALUES (@userID,@userName+' köyü',39,@x,@y,0,100)
    
    declare @vID int
    set @vID = (select vID from Villages where vX=@x and vY=@y)
    
    IF @vID is null GOTO PROBLEM
    
    Insert into VillageMerchants Values(@vID,0,0)
    
    declare @i int,@j int
    set @i = 1
    while @i<14
    begin
		set @j= case when @i < 8 then 1 else 0 end
		INSERT INTO VillageBuildings ([vID],[bID],[bLevel])
		 VALUES (@vID,@i,@j)
		set @i=@i+1
	end
	
	Update VillageBuildings set buildable=1 where vID=@vID and bID<8
	
	Update VillageBuildings set buildable=0 where vID=@vID and bID>7
	
	set @i = 1
	while @i<4
	begin
		INSERT INTO VillageResources([vID],[rID],[rCount])
		 VALUES (@vID,@i,750)
		set @i=@i+1
	end
	
	set @i = 1
	while @i<8
	begin
		INSERT INTO VillageUnits([vID],[uID],[uCount],[ouCount])
		 VALUES (@vID,@i,0,0)
		set @i=@i+1
	end
	COMMIT tran
	return 1
	PROBLEM:
	IF @userID is null or @vID is null
	begin
	 ROLLBACK tran
	 return 0
	end
END


GO

-- ===== SQL_STORED_PROCEDURE AddVillage
-- =============================================
-- Author:		<Author,,Name>
-- Create date: <Create Date,,>
-- Description:	<Description,,>
-- =============================================
CREATE PROCEDURE [dbo].[AddVillage] (@userID int)
AS
BEGIN
	SET NOCOUNT ON;

	declare @x int,@y int
	Select top 1 @x=vX,@y=vY from Coordinates order by NEWID()
	Delete from Coordinates where vX=@x and vY=@y
	
    INSERT INTO Villages ([uID],[vName],[vPoint],[vX],[vY],[vPopulation],[Loyalty])
     VALUES (@userID,(Select userName from Users where userID=@userID)+' köyü',39,@x,@y,0,100)
    
    declare @vID int
    set @vID = (select vID from Villages where vX=@x and vY=@y)
    
    Insert into VillageMerchants Values(@vID,0,0)
    
    declare @i int,@j int
    set @i = 1
    while @i<14
    begin
		set @j= case when @i < 8 then 1 else 0 end
		INSERT INTO VillageBuildings ([vID],[bID],[bLevel])
		 VALUES (@vID,@i,@j)
		set @i=@i+1
	end
	
	Update VillageBuildings set buildable=1 where vID=@vID and bID<8
	
	Update VillageBuildings set buildable=0 where vID=@vID and bID>7
	
	set @i = 1
	while @i<4
	begin
		INSERT INTO VillageResources([vID],[rID],[rCount])
		 VALUES (@vID,@i,750)
		set @i=@i+1
	end
	
	set @i = 1
	while @i<8
	begin
		INSERT INTO VillageUnits([vID],[uID],[uCount],[ouCount])
		 VALUES (@vID,@i,0,0)
		set @i=@i+1
	end
END

GO

-- ===== SQL_STORED_PROCEDURE BinaKontrol

-- =============================================
-- Author:		<Tunç Gültürk>
-- Create date: <14.05.2012>
-- Description:	<Süre Kontrol Prosedürü>
-- =============================================
CREATE PROCEDURE [dbo].[BinaKontrol] 
AS
BEGIN
	SET NOCOUNT ON;
	
	Declare @tablo table(
		tur int,
		islemID int,
		mtur int,
		vID int,
		bID int,		
		islem int,
		kil int,
		odun int,
		demir int,
		endtime datetime,
		gvID int,
		mCount int,
		issended bit,
		uID int,
		sayi int);
	
	Declare @tur int;
	Declare @mtur int;
	
	--İLK DEĞER--	
	INSERT INTO @tablo Select TOP 1 * from (Select tur,islemID,mtur,vID,bID,islem,kil,odun,demir,endtime,gvID,mCount,issended,null as uID,null as sayi from (Select 0 as tur,islemID,null as mtur,vID,bID,islem,kil,odun,demir,endtime,null as gvID,null as mCount,null as issended from BinaIslem 
					UNION 
					Select 1 as tur,s.islemID,s.mtur,s.vID,null as bID,null as islem,s.kil,s.odun,s.demir,s.endtime,s.gvID,s.mCount,s.issended from (Select islemID,0 as mtur,vID,gvID,kil,odun,demir,mCount,gtime as endtime,issended from MarketIslem where issended=0
					UNION
					Select islemID,1 as mtur,vID,gvID,null as kil,null as odun,null as demir,mCount,rtime as endtime,null as issended from MarketIslem) s) ss
					UNION
					Select 2 as tur,islemID,null as mtur,vID,null as bID,null as islem,kil,odun,demir,sdate as endtime,null as gvID,null as mCount,null as issended,uID,sayi from AskerIslem
					UNION
					Select 3 as tur,ss.islemID,ss.stur as mtur,ss.vID,null as bID,null as islem,ss.kil,ss.odun,ss.demir,ss.endtime,ss.gvID,null as mCount,ss.issended,null as uID,null as sayi from (Select 0 as stur,islemID,vID,gvID,gtime as endtime,kil,odun,demir,issended from SaldiriIslem where issended=0	
					UNION
					Select 1 as stur,islemID,vID,gvID,rtime as endtime,kil,odun,demir,issended from SaldiriIslem) ss) sss where sss.endtime <GETDATE() order by endtime asc	

	while (Select islemID from @tablo) is not null
	begin
		set @tur = (Select tur from @tablo)
		
		IF(@tur=0)
		begin
			Update VillageBuildings set 
				bLevel = bLevel+(Select islem from @tablo)
				where vID=(Select vID from @tablo) and
					bID=(Select bID from @tablo);
			Delete from BinaIslem where islemID=(Select islemID from @tablo) and endtime<GETDATE();
			Delete from @tablo;
		end
		
		ELSE IF(@tur=1)
		begin
			set @mtur = (Select mtur from @tablo)
			
			IF(@mtur = 0 and (Select issended from @tablo)=0)
			begin
				Update VillageResources set rCount+=(Select odun from @tablo) where vID=(Select gvID from @tablo) and rID=1
				Update VillageResources set rCount+=(Select kil from @tablo) where vID=(Select gvID from @tablo) and rID=2
				Update VillageResources set rCount+=(Select demir from @tablo) where vID=(Select gvID from @tablo) and rID=3
				Update MarketIslem set issended=1,odun = 0, kil = 0, demir = 0 where islemID = (Select islemID from @tablo)
				Insert into MarketRapor Values((Select vID from @tablo),(Select gvID from @tablo),(Select odun from @tablo),
					(Select kil from @tablo),(Select demir from @tablo),GETDATE(),0,0,0)
				Update @tablo set odun = 0, kil = 0, demir = 0
			end
			ELSE
			begin
				IF(@mtur=1)
				begin
					Update VillageResources set rCount+=(Select odun from MarketIslem where islemID=(Select islemID from @tablo)) where vID=(Select vID from MarketIslem where islemID=(Select islemID from @tablo)) and rID=1
					Update VillageResources set rCount+=(Select kil from MarketIslem where islemID=(Select islemID from @tablo)) where vID=(Select vID from MarketIslem where islemID=(Select islemID from @tablo)) and rID=2
					Update VillageResources set rCount+=(Select demir from MarketIslem where islemID=(Select islemID from @tablo)) where vID=(Select vID from MarketIslem where islemID=(Select islemID from @tablo)) and rID=3
					Delete from MarketIslem where islemID = (Select islemID from @tablo)
				end
			end
		end
		
		ELSE IF(@tur=2)
		begin
			Declare @birimsure int,@i int,@j int
			set @birimsure = (Select uTime from Units where uID = (Select uID from @tablo))
			--set @i = FLOOR(DATEDIFF(second,(Select endtime from @tablo),GETDATE())/(Select uTime from Units where uID=(Select uID from @tablo)))
			set @j = (select sayi from @tablo)
				IF (@j>1)
				begin
					Update AskerIslem set sayi-=1,sdate=DATEADD(second,@birimsure,sdate) where islemID=(select islemID from @tablo)
					Update VillageUnits set uCount+=1 where vID=(select vID from @tablo) and uID=(select uID from @tablo)
				end
				ELSE
				begin
					Update VillageUnits set uCount+=1 where vID=(select vID from @tablo) and uID=(select uID from @tablo)
					Delete from AskerIslem where islemID=(select islemID from @tablo)
				end
		end
		ELSE IF(@tur=3)
		begin
			set @mtur = (Select mtur from @tablo)
			
			IF(@mtur = 0 and (Select issended from @tablo)=0)
			begin
				Declare @AS float,@PS float,@AA float,@PA float,@duvar float,@sans float,@AAY float,@APY float,@DAY float,@DPY float,@temp float,@DK float,@AK float
				set @AA = (Select SUM(u.uAttack*s.uCount) from SaldiriOrdu s inner join Units u on u.uID=s.uID where islemID=(Select islemID from @tablo) and u.uID in (5,6))
				set @PA = (Select SUM(u.uAttack*s.uCount) from SaldiriOrdu s inner join Units u on u.uID=s.uID where islemID=(Select islemID from @tablo) and u.uID<4)
				set @AS = (Select SUM((vu.uCount-ouCount)*u.uCDefense) from VillageUnits vu inner join Units u on u.uID=vu.uID where vu.vID=(Select gvID from @tablo))
				set @PS = (Select SUM((vu.uCount-ouCount)*u.uGDefense) from VillageUnits vu inner join Units u on u.uID=vu.uID where vu.vID=(Select gvID from @tablo))
				
				set @duvar = (Select ISNULL((Select wDefense from WallDefense w where w.bLevel = (Select bLevel from VillageBuildings where bID=11 and vID=(Select gvID from @tablo))),0))
				
				Declare @maxRandomValue tinyint = 50,@minRandomValue tinyint = 0; 
				set @sans = 50-(Select Cast(((@maxRandomValue + 1) - @minRandomValue)* Rand() + @minRandomValue As tinyint))
				
				set @AS = @AS * (@duvar + 100 - @sans)/100;
				set @PS = @PS * (@duvar + 100 - @sans)/100;
				
				IF(@AS = 0) set @AAY = 0
				ELSE set @AAY = @AA*100/@AS
				
				IF(@PS = 0) set @APY = 0
				ELSE set @APY = @PA*100/@PS
				
				IF(@AA = 0) set @DAY = 0
				ELSE set @DAY = @AS*100/@AA
				
				IF(@PA = 0) set @DPY = 0
				ELSE set @DPY = @PS*100/@PA
				
				IF (@AAY = 0 AND @APY = 0 and @DAY = 0 and @DPY = 0)
				begin
					set @DK = 0
					set @AK = 0
				end
				
				else
				begin
					IF (@AAY > 100) 
					begin 
						set @temp = 100 
						set @DK = 100 
					end
					ELSE set @temp = @AAY

					IF (@temp = 100) 
					begin 
						set @AK = @DAY / 2
						set @DK = 100
					end
					
					ELSE
					begin
						set @APY = (@PA * 100 / (@PS * (100 - @temp) / 100));
						
						IF (@APY > 100)
						begin
							set @DK = 100;
							set @AK = @DPY / 2;
						end
						else
						begin
							set @DK = (@APY + @AAY) / 2;
							set @AK = 100;
						end
					end
				end
				
				Declare @SKmizrak int,@SKkilic int,@SKbaltaci int,@SKcasus int,@SKhafif int,@SKagir int,@SKmisyoner int,
						@DKmizrak int,@DKkilic int,@DKbaltaci int,@DKcasus int,@DKhafif int,@DKagir int,@DKmisyoner int
				
				set @SKmizrak = ROUND((Select uCount from SaldiriOrdu where uID=1 and islemID=(Select islemID from @tablo))*@AK/100,0)
				set @SKkilic = ROUND((Select uCount from SaldiriOrdu where uID=2 and islemID=(Select islemID from @tablo))*@AK/100,0)
				set @SKbaltaci = ROUND((Select uCount from SaldiriOrdu where uID=3 and islemID=(Select islemID from @tablo))*@AK/100,0)
				set @SKhafif = ROUND((Select uCount from SaldiriOrdu where uID=5 and islemID=(Select islemID from @tablo))*@AK/100,0)
				set @SKagir = ROUND((Select uCount from SaldiriOrdu where uID=6 and islemID=(Select islemID from @tablo))*@AK/100,0)
				set @SKmisyoner = ROUND((Select uCount from SaldiriOrdu where uID=7 and islemID=(Select islemID from @tablo))*@AK/100,0)
				IF((Select uCount-ouCount from VillageUnits where uID=4 and vID=(Select gvID from @tablo))>(Select uCount from SaldiriOrdu where uID=4 and islemID=(Select islemID from @tablo)))
				begin
					set @SKcasus = (Select uCount from SaldiriOrdu where uID=4 and islemID=(Select islemID from @tablo))
				end
				ELSE
				begin
					set @SKcasus = (Select uCount-ouCount from VillageUnits where uID=4 and vID=(Select gvID from @tablo))
				end
				
				set @DKmizrak = ROUND((Select uCount-ouCount from VillageUnits where uID=1 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKkilic = ROUND((Select uCount-ouCount from VillageUnits where uID=2 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKbaltaci = ROUND((Select uCount-ouCount from VillageUnits where uID=3 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKcasus = ROUND((Select uCount-ouCount from VillageUnits where uID=4 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKhafif = ROUND((Select uCount-ouCount from VillageUnits where uID=5 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKagir = ROUND((Select uCount-ouCount from VillageUnits where uID=6 and vID=(Select gvID from @tablo))*@DK/100,0)
				set @DKmisyoner = ROUND((Select uCount-ouCount from VillageUnits where uID=7 and vID=(Select gvID from @tablo))*@DK/100,0)
				
				Declare @GNMT float,@gkil int,@godun int,@gdemir int,@dkil int,@dodun int,@ddemir int,@misreduce int,@winner int,@mis int,@oldLoyalty int,
				@userId int,@guserId int
				
				set @userId = (Select uID from Villages where vID=(Select vID from @tablo))
				set @guserId = (Select uID from Villages where vID=(Select gvID from @tablo))

				set @GNMT = (Select SUM(s.uCount*u.uCarry)*(100-@AK)/100 from SaldiriOrdu s inner join Units u on s.uID=u.uID where s.islemID=(Select islemID from @tablo))
				
				IF(@GNMT = 0)
				begin
					set @gkil = 0
					set @godun = 0
					set @gdemir = 0
				end
				ELSE
				begin
					-- Kaynakların mevcut miktarlarını al
					SET @dodun = (SELECT rCount FROM VillageResources WHERE rID = 1 AND vID = (SELECT gvID FROM @tablo));
					SET @dkil = (SELECT rCount FROM VillageResources WHERE rID = 2 AND vID = (SELECT gvID FROM @tablo));
					SET @ddemir = (SELECT rCount FROM VillageResources WHERE rID = 3 AND vID = (SELECT gvID FROM @tablo));
					
					-- Her kaynaktan alacak miktarı hesapla
					SET @gkil = CASE WHEN @dkil < ROUND(@GNMT / 3.0, 0) THEN @dkil ELSE ROUND(@GNMT / 3.0, 0) END;
					SET @godun = CASE WHEN @dodun < ROUND(@GNMT / 3.0, 0) THEN @dodun ELSE ROUND(@GNMT / 3.0, 0) END;
					SET @gdemir = CASE WHEN @ddemir < ROUND(@GNMT / 3.0, 0) THEN @ddemir ELSE ROUND(@GNMT / 3.0, 0) END;
					
					-- Kalan kapasiteyi hesapla
					DECLARE @kalanKapasite INT = @GNMT - (@gkil + @godun + @gdemir);
					
					-- Kalan kapasite varsa, kaynakları adil şekilde dağıt
					IF @kalanKapasite > 0
					BEGIN
					    -- Ek kaynaklar
					    DECLARE @ekKil INT = CASE WHEN @dkil > @gkil THEN @dkil - @gkil ELSE 0 END;
					    DECLARE @ekOdun INT = CASE WHEN @dodun > @godun THEN @dodun - @godun ELSE 0 END;
					    DECLARE @ekDemir INT = CASE WHEN @ddemir > @gdemir THEN @ddemir - @gdemir ELSE 0 END;
					
					    SET @gkil = @gkil + CASE WHEN @ekKil >= @kalanKapasite THEN @kalanKapasite ELSE @ekKil END;
					    SET @kalanKapasite = @kalanKapasite - CASE WHEN @ekKil >= @kalanKapasite THEN @kalanKapasite ELSE @ekKil END;
					
					    SET @godun = @godun + CASE WHEN @ekOdun >= @kalanKapasite THEN @kalanKapasite ELSE @ekOdun END;
					    SET @kalanKapasite = @kalanKapasite - CASE WHEN @ekOdun >= @kalanKapasite THEN @kalanKapasite ELSE @ekOdun END;
					
					    SET @gdemir = @gdemir + CASE WHEN @ekDemir >= @kalanKapasite THEN @kalanKapasite ELSE @ekDemir END;
						
						SET @godun = CASE WHEN @godun < 0 THEN 0 ELSE @godun END;
						SET @gkil = CASE WHEN @gkil < 0 THEN 0 ELSE @gkil END;
						SET @gdemir = CASE WHEN @gdemir < 0 THEN 0 ELSE @gdemir END;
					END
				end
				
				DECLARE @koysayi int = 0;
				set @koysayi = (Select ISNULL(Count(*),0) as koySayi from Villages where uId = (Select top 1 uID from Villages where vID=(Select gvID from @tablo)))
				IF ((Select uCount from SaldiriOrdu where uID=7 and islemID=(select islemID from @tablo))>@SKmisyoner and @koysayi > 1)				
				begin
					Declare @maxRandomValue1 tinyint = 30,@minRandomValue1 tinyint = 20; 
					set @misreduce =(Select Cast(((@maxRandomValue1 + 1) - @minRandomValue1)* Rand() + @minRandomValue1 As tinyint))
					set @mis = 1
					Select @oldLoyalty = Loyalty from Villages where vID=(Select gvID from @tablo)
					Update Villages set Loyalty-= @misreduce where vID=(Select gvID from @tablo)
					IF((Select Loyalty from Villages where vID=(Select gvID from @tablo))<0)
					begin
						Update Villages set uID=(Select uID from Villages where vID=(Select vID from @tablo)),Loyalty=20 where vID=(Select gvID from @tablo)
						Update SaldiriOrdu set uCount-=1 where islemID=(select islemID from @tablo) and uID=7	
						Update VillageUnits set uCount-=1,ouCount-=1 where uID=7 and vID=(Select vID from @tablo)
					end
				end
				ELSE
				begin
					set @mis = 0
					set @misreduce = 0
					set @oldLoyalty = 0
				end
				
				IF(@AK=100) set @winner=1
				ELSE set @winner=0
				
				Declare @walllevel int,@wkil int,@wodun int,@wdemir int,@isscouted int
				IF((Select uCount from SaldiriOrdu where uID=4 and islemID=(Select islemID from @tablo))-@SKcasus>0)
				begin
					set @walllevel = (Select bLevel from VillageBuildings where bID=11 and vID=(Select gvID from @tablo))
					set @wodun = (Select rCount from VillageResources where rID=1 and vID=(Select gvID from @tablo))
					set @wkil = (Select rCount from VillageResources where rID=2 and vID=(Select gvID from @tablo))
					set @wdemir = (Select rCount from VillageResources where rID=3 and vID=(Select gvID from @tablo))
					set @isscouted = 1
				end
				ELSE
				begin
					set @walllevel = 0
					set @wodun = 0
					set @wkil = 0
					set @wdemir = 0
					set @isscouted = 0
				end
				
				Insert into SaldiriRapor 
					Values((Select vID from @tablo),(Select gvID from @tablo),@gkil,@godun,@gdemir,0,0,0,0,GETDATE(),@winner,@walllevel,@wkil,@wodun,@wdemir,@isscouted,@mis,@misreduce,@oldLoyalty,@userId,@guserId,@sans)
				Declare @reportID int
				set @reportID = (Select MAX(reportID) from SaldiriRapor where vID=(Select vID from @tablo) and gvID=(Select gvID from @tablo))
				
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=1 and islemID=(Select islemID from @tablo)),skCount=@SKmizrak,dCount=(Select uCount-ouCount from VillageUnits where uID=1 and vID=(Select gvID from @tablo)),dkCount=@DKmizrak where uID=1 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=2 and islemID=(Select islemID from @tablo)),skCount=@SKkilic,dCount=(Select uCount-ouCount from VillageUnits where uID=2 and vID=(Select gvID from @tablo)),dkCount=@DKkilic where uID=2 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=3 and islemID=(Select islemID from @tablo)),skCount=@SKbaltaci,dCount=(Select uCount-ouCount from VillageUnits where uID=3 and vID=(Select gvID from @tablo)),dkCount=@DKbaltaci where uID=3 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=4 and islemID=(Select islemID from @tablo)),skCount=@SKcasus,dCount=(Select uCount-ouCount from VillageUnits where uID=4 and vID=(Select gvID from @tablo)),dkCount=@DKcasus where uID=4 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=5 and islemID=(Select islemID from @tablo)),skCount=@SKhafif,dCount=(Select uCount-ouCount from VillageUnits where uID=5 and vID=(Select gvID from @tablo)),dkCount=@DKhafif where uID=5 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=6 and islemID=(Select islemID from @tablo)),skCount=@SKagir,dCount=(Select uCount-ouCount from VillageUnits where uID=6 and vID=(Select gvID from @tablo)),dkCount=@DKagir where uID=6 and reportID=@reportID
				UPDATE RaporOrdu set sCount = (Select uCount from SaldiriOrdu where uID=7 and islemID=(Select islemID from @tablo)),skCount=@SKmisyoner,dCount=(Select uCount-ouCount from VillageUnits where uID=7 and vID=(Select gvID from @tablo)),dkCount=@DKmisyoner where uID=7 and reportID=@reportID
				
				UPDATE SaldiriOrdu set uCount-=@SKmizrak where uID=1 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKkilic where uID=2 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKbaltaci where uID=3 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKcasus where uID=4 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKhafif where uID=5 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKagir where uID=6 and islemID=(Select islemID from @tablo)
				UPDATE SaldiriOrdu set uCount-=@SKmisyoner where uID=7 and islemID=(Select islemID from @tablo)
				
				UPDATE VillageUnits set uCount-=@SKmizrak where uID=1 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKkilic where uID=2 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKbaltaci where uID=3 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKcasus where uID=4 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKhafif where uID=5 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKagir where uID=6 and vID=(Select vID from @tablo)
				UPDATE VillageUnits set uCount-=@SKmisyoner where uID=7 and vID=(Select vID from @tablo)
				
				UPDATE VillageUnits set uCount-=@DKmizrak where uID=1 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKkilic where uID=2 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKbaltaci where uID=3 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKcasus where uID=4 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKhafif where uID=5 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKagir where uID=6 and vID=(Select gvID from @tablo)
				UPDATE VillageUnits set uCount-=@DKmisyoner where uID=7 and vID=(Select gvID from @tablo)
				
				Update VillageResources set rCount-=@godun where vID=(Select gvID from @tablo) and rID=1
				Update VillageResources set rCount-=@gkil where vID=(Select gvID from @tablo) and rID=2
				Update VillageResources set rCount-=@gdemir where vID=(Select gvID from @tablo) and rID=3

				Update VillageResources set rCount = 0 where rCount<0;
				
				UPDATE SaldiriIslem set issended=1,kil=@gkil,odun=@godun,demir=@gdemir where islemID=(Select islemID from @tablo)
				IF(@AK=100)
				begin
					Delete from SaldiriIslem where islemID = (Select islemID from @tablo)
				end
			end
			ELSE
			begin
				IF(@mtur=1)
				begin
					Update VillageResources set rCount+=(Select odun from @tablo) where vID=(Select vID from @tablo) and rID=1
					Update VillageResources set rCount+=(Select kil from @tablo) where vID=(Select vID from @tablo) and rID=2
					Update VillageResources set rCount+=(Select demir from @tablo) where vID=(Select vID from @tablo) and rID=3
					Delete from SaldiriIslem where islemID = (Select islemID from @tablo)
				end
			end
		end
		Delete from @tablo
		--SONRAKİ--
	INSERT INTO @tablo Select TOP 1 * from (Select tur,islemID,mtur,vID,bID,islem,kil,odun,demir,endtime,gvID,mCount,issended,null as uID,null as sayi from (Select 0 as tur,islemID,null as mtur,vID,bID,islem,kil,odun,demir,endtime,null as gvID,null as mCount,null as issended from BinaIslem 
					UNION 
					Select 1 as tur,s.islemID,s.mtur,s.vID,null as bID,null as islem,s.kil,s.odun,s.demir,s.endtime,s.gvID,s.mCount,s.issended from (Select islemID,0 as mtur,vID,gvID,kil,odun,demir,mCount,gtime as endtime,issended from MarketIslem where issended=0
					UNION
					Select islemID,1 as mtur,vID,gvID,null as kil,null as odun,null as demir,mCount,rtime as endtime,null as issended from MarketIslem) s) ss
					UNION
					Select 2 as tur,islemID,null as mtur,vID,null as bID,null as islem,kil,odun,demir,sdate as endtime,null as gvID,null as mCount,null as issended,uID,sayi from AskerIslem
					UNION
					Select 3 as tur,ss.islemID,ss.stur as mtur,ss.vID,null as bID,null as islem,ss.kil,ss.odun,ss.demir,ss.endtime,ss.gvID,null as mCount,ss.issended,null as uID,null as sayi from (Select 0 as stur,islemID,vID,gvID,gtime as endtime,kil,odun,demir,issended from SaldiriIslem where issended=0	
					UNION
					Select 1 as stur,islemID,vID,gvID,rtime as endtime,kil,odun,demir,issended from SaldiriIslem) ss) sss where sss.endtime <GETDATE() order by endtime asc	

	end
END

GO

-- ===== SQL_STORED_PROCEDURE DeleteUser

-- =============================================
-- Author:		<Tunç Gültürk>
-- Create date: <10/03/2012>
-- Description:	<Kullanıcı Silme Prosedürü>
-- =============================================
CREATE PROCEDURE [dbo].[DeleteUser](@userName nvarchar(50))
AS
BEGIN
	SET NOCOUNT ON;

	declare @userID int
	set @userID = (select userID from Users where userName=@userName)
	
	Update Villages set vName='Haydut Köyü' where uID=@userID
	
	Update Villages set uID=1 where uID=@userID
	
    Delete from Users where userName=@userName
END


GO

-- ===== SQL_STORED_PROCEDURE DeleteVillage

-- =============================================
-- Author:		<Tunç Gültürk>
-- Create date: <10/03/2012>
-- Description:	<Köy Silme Prosedürü>
-- =============================================
CREATE PROCEDURE [dbo].[DeleteVillage] (@vID int)
AS
BEGIN
	SET NOCOUNT ON;

	Declare @vX int,@vY int
	
	Select @vX=vX,@vY=vY from Villages where vID=@vID
	
	Insert into Coordinates Values(@vX,@vY)
	 
    Delete from VillageBuildings where vID=@vID
    
    Delete from VillageUnits where vID = @vID
    
    Delete from VillageResources where vID=@vID
    
    Delete from VillageMerchants where vID=@vID
    
    Delete from Villages where vID = @vID
END

GO

-- ===== SQL_STORED_PROCEDURE sp_alterdiagram

	CREATE PROCEDURE dbo.sp_alterdiagram
	(
		@diagramname 	sysname,
		@owner_id	int	= null,
		@version 	int,
		@definition 	varbinary(max)
	)
	WITH EXECUTE AS 'dbo'
	AS
	BEGIN
		set nocount on
	
		declare @theId 			int
		declare @retval 		int
		declare @IsDbo 			int
		
		declare @UIDFound 		int
		declare @DiagId			int
		declare @ShouldChangeUID	int
	
		if(@diagramname is null)
		begin
			RAISERROR ('Invalid ARG', 16, 1)
			return -1
		end
	
		execute as caller;
		select @theId = DATABASE_PRINCIPAL_ID();	 
		select @IsDbo = IS_MEMBER(N'db_owner'); 
		if(@owner_id is null)
			select @owner_id = @theId;
		revert;
	
		select @ShouldChangeUID = 0
		select @DiagId = diagram_id, @UIDFound = principal_id from dbo.sysdiagrams where principal_id = @owner_id and name = @diagramname 
		
		if(@DiagId IS NULL or (@IsDbo = 0 and @theId <> @UIDFound))
		begin
			RAISERROR ('Diagram does not exist or you do not have permission.', 16, 1);
			return -3
		end
	
		if(@IsDbo <> 0)
		begin
			if(@UIDFound is null or USER_NAME(@UIDFound) is null) -- invalid principal_id
			begin
				select @ShouldChangeUID = 1 ;
			end
		end

		-- update dds data			
		update dbo.sysdiagrams set definition = @definition where diagram_id = @DiagId ;

		-- change owner
		if(@ShouldChangeUID = 1)
			update dbo.sysdiagrams set principal_id = @theId where diagram_id = @DiagId ;

		-- update dds version
		if(@version is not null)
			update dbo.sysdiagrams set version = @version where diagram_id = @DiagId ;

		return 0
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_creatediagram

	CREATE PROCEDURE dbo.sp_creatediagram
	(
		@diagramname 	sysname,
		@owner_id		int	= null, 	
		@version 		int,
		@definition 	varbinary(max)
	)
	WITH EXECUTE AS 'dbo'
	AS
	BEGIN
		set nocount on
	
		declare @theId int
		declare @retval int
		declare @IsDbo	int
		declare @userName sysname
		if(@version is null or @diagramname is null)
		begin
			RAISERROR (N'E_INVALIDARG', 16, 1);
			return -1
		end
	
		execute as caller;
		select @theId = DATABASE_PRINCIPAL_ID(); 
		select @IsDbo = IS_MEMBER(N'db_owner');
		revert; 
		
		if @owner_id is null
		begin
			select @owner_id = @theId;
		end
		else
		begin
			if @theId <> @owner_id
			begin
				if @IsDbo = 0
				begin
					RAISERROR (N'E_INVALIDARG', 16, 1);
					return -1
				end
				select @theId = @owner_id
			end
		end
		-- next 2 line only for test, will be removed after define name unique
		if EXISTS(select diagram_id from dbo.sysdiagrams where principal_id = @theId and name = @diagramname)
		begin
			RAISERROR ('The name is already used.', 16, 1);
			return -2
		end
	
		insert into dbo.sysdiagrams(name, principal_id , version, definition)
				VALUES(@diagramname, @theId, @version, @definition) ;
		
		select @retval = @@IDENTITY 
		return @retval
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_dropdiagram

	CREATE PROCEDURE dbo.sp_dropdiagram
	(
		@diagramname 	sysname,
		@owner_id	int	= null
	)
	WITH EXECUTE AS 'dbo'
	AS
	BEGIN
		set nocount on
		declare @theId 			int
		declare @IsDbo 			int
		
		declare @UIDFound 		int
		declare @DiagId			int
	
		if(@diagramname is null)
		begin
			RAISERROR ('Invalid value', 16, 1);
			return -1
		end
	
		EXECUTE AS CALLER;
		select @theId = DATABASE_PRINCIPAL_ID();
		select @IsDbo = IS_MEMBER(N'db_owner'); 
		if(@owner_id is null)
			select @owner_id = @theId;
		REVERT; 
		
		select @DiagId = diagram_id, @UIDFound = principal_id from dbo.sysdiagrams where principal_id = @owner_id and name = @diagramname 
		if(@DiagId IS NULL or (@IsDbo = 0 and @UIDFound <> @theId))
		begin
			RAISERROR ('Diagram does not exist or you do not have permission.', 16, 1)
			return -3
		end
	
		delete from dbo.sysdiagrams where diagram_id = @DiagId;
	
		return 0;
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_helpdiagramdefinition

	CREATE PROCEDURE dbo.sp_helpdiagramdefinition
	(
		@diagramname 	sysname,
		@owner_id	int	= null 		
	)
	WITH EXECUTE AS N'dbo'
	AS
	BEGIN
		set nocount on

		declare @theId 		int
		declare @IsDbo 		int
		declare @DiagId		int
		declare @UIDFound	int
	
		if(@diagramname is null)
		begin
			RAISERROR (N'E_INVALIDARG', 16, 1);
			return -1
		end
	
		execute as caller;
		select @theId = DATABASE_PRINCIPAL_ID();
		select @IsDbo = IS_MEMBER(N'db_owner');
		if(@owner_id is null)
			select @owner_id = @theId;
		revert; 
	
		select @DiagId = diagram_id, @UIDFound = principal_id from dbo.sysdiagrams where principal_id = @owner_id and name = @diagramname;
		if(@DiagId IS NULL or (@IsDbo = 0 and @UIDFound <> @theId ))
		begin
			RAISERROR ('Diagram does not exist or you do not have permission.', 16, 1);
			return -3
		end

		select version, definition FROM dbo.sysdiagrams where diagram_id = @DiagId ; 
		return 0
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_helpdiagrams

	CREATE PROCEDURE dbo.sp_helpdiagrams
	(
		@diagramname sysname = NULL,
		@owner_id int = NULL
	)
	WITH EXECUTE AS N'dbo'
	AS
	BEGIN
		DECLARE @user sysname
		DECLARE @dboLogin bit
		EXECUTE AS CALLER;
			SET @user = USER_NAME();
			SET @dboLogin = CONVERT(bit,IS_MEMBER('db_owner'));
		REVERT;
		SELECT
			[Database] = DB_NAME(),
			[Name] = name,
			[ID] = diagram_id,
			[Owner] = USER_NAME(principal_id),
			[OwnerID] = principal_id
		FROM
			sysdiagrams
		WHERE
			(@dboLogin = 1 OR USER_NAME(principal_id) = @user) AND
			(@diagramname IS NULL OR name = @diagramname) AND
			(@owner_id IS NULL OR principal_id = @owner_id)
		ORDER BY
			4, 5, 1
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_renamediagram

	CREATE PROCEDURE dbo.sp_renamediagram
	(
		@diagramname 		sysname,
		@owner_id		int	= null,
		@new_diagramname	sysname
	
	)
	WITH EXECUTE AS 'dbo'
	AS
	BEGIN
		set nocount on
		declare @theId 			int
		declare @IsDbo 			int
		
		declare @UIDFound 		int
		declare @DiagId			int
		declare @DiagIdTarg		int
		declare @u_name			sysname
		if((@diagramname is null) or (@new_diagramname is null))
		begin
			RAISERROR ('Invalid value', 16, 1);
			return -1
		end
	
		EXECUTE AS CALLER;
		select @theId = DATABASE_PRINCIPAL_ID();
		select @IsDbo = IS_MEMBER(N'db_owner'); 
		if(@owner_id is null)
			select @owner_id = @theId;
		REVERT;
	
		select @u_name = USER_NAME(@owner_id)
	
		select @DiagId = diagram_id, @UIDFound = principal_id from dbo.sysdiagrams where principal_id = @owner_id and name = @diagramname 
		if(@DiagId IS NULL or (@IsDbo = 0 and @UIDFound <> @theId))
		begin
			RAISERROR ('Diagram does not exist or you do not have permission.', 16, 1)
			return -3
		end
	
		-- if((@u_name is not null) and (@new_diagramname = @diagramname))	-- nothing will change
		--	return 0;
	
		if(@u_name is null)
			select @DiagIdTarg = diagram_id from dbo.sysdiagrams where principal_id = @theId and name = @new_diagramname
		else
			select @DiagIdTarg = diagram_id from dbo.sysdiagrams where principal_id = @owner_id and name = @new_diagramname
	
		if((@DiagIdTarg is not null) and  @DiagId <> @DiagIdTarg)
		begin
			RAISERROR ('The name is already used.', 16, 1);
			return -2
		end		
	
		if(@u_name is null)
			update dbo.sysdiagrams set [name] = @new_diagramname, principal_id = @theId where diagram_id = @DiagId
		else
			update dbo.sysdiagrams set [name] = @new_diagramname where diagram_id = @DiagId
		return 0
	END
	
GO

-- ===== SQL_STORED_PROCEDURE sp_upgraddiagrams

	CREATE PROCEDURE dbo.sp_upgraddiagrams
	AS
	BEGIN
		IF OBJECT_ID(N'dbo.sysdiagrams') IS NOT NULL
			return 0;
	
		CREATE TABLE dbo.sysdiagrams
		(
			name sysname NOT NULL,
			principal_id int NOT NULL,	-- we may change it to varbinary(85)
			diagram_id int PRIMARY KEY IDENTITY,
			version int,
	
			definition varbinary(max)
			CONSTRAINT UK_principal_name UNIQUE
			(
				principal_id,
				name
			)
		);


		/* Add this if we need to have some form of extended properties for diagrams */
		/*
		IF OBJECT_ID(N'dbo.sysdiagram_properties') IS NULL
		BEGIN
			CREATE TABLE dbo.sysdiagram_properties
			(
				diagram_id int,
				name sysname,
				value varbinary(max) NOT NULL
			)
		END
		*/

		IF OBJECT_ID(N'dbo.dtproperties') IS NOT NULL
		begin
			insert into dbo.sysdiagrams
			(
				[name],
				[principal_id],
				[version],
				[definition]
			)
			select	 
				convert(sysname, dgnm.[uvalue]),
				DATABASE_PRINCIPAL_ID(N'dbo'),			-- will change to the sid of sa
				0,							-- zero for old format, dgdef.[version],
				dgdef.[lvalue]
			from dbo.[dtproperties] dgnm
				inner join dbo.[dtproperties] dggd on dggd.[property] = 'DtgSchemaGUID' and dggd.[objectid] = dgnm.[objectid]	
				inner join dbo.[dtproperties] dgdef on dgdef.[property] = 'DtgSchemaDATA' and dgdef.[objectid] = dgnm.[objectid]
				
			where dgnm.[property] = 'DtgSchemaNAME' and dggd.[uvalue] like N'_EA3E6268-D998-11CE-9454-00AA00A3F36E_' 
			return 2;
		end
		return 1;
	END
	
GO

-- ===== SQL_TRIGGER askerIslemSureAyarla

Create TRIGGER [dbo].[askerIslemSureAyarla] ON [dbo].[AskerIslem] 
AFTER DELETE
AS 
BEGIN
	Declare @vID int,@unitId int,@endtime datetime,@kil float,@odun float,@demir float,@sure int,@islemID int
	declare @unitList table (Id int)
	Select @vID=vID,@unitId=uId,@endtime=enddate,@kil=kil,@odun=odun,@demir=demir,@islemID=islemID from DELETED
	if @endtime>GETDATE()
	begin
	    IF @unitId < 4
BEGIN
    INSERT INTO @unitList (Id)
    VALUES (1), (2), (3);
END
ELSE IF @unitId < 7
BEGIN
    INSERT INTO @unitList (Id)
    VALUES (4), (5), (6);
END
ELSE IF @unitId = 7
BEGIN
    INSERT INTO @unitList (Id)
    VALUES (7);
END

	DECLARE @oncekiEndtime DATETIME;

    SELECT @oncekiEndtime = MAX(enddate)  
    FROM AskerIslem
    WHERE enddate < @endtime and vID = @vID and uID in (Select * from @unitList);  

	IF @oncekiEndtime IS NULL
    BEGIN
        SET @sure = DATEDIFF(SECOND, GETDATE(), @endtime);  
    END
    ELSE
    BEGIN
        SET @sure = DATEDIFF(SECOND, @oncekiEndtime, @endtime);  
    END

		Update AskerIslem set enddate=DATEADD(SECOND, -@sure, enddate) where vID=@vID and islemID>@islemID and uID in (Select * from @unitList)
		Update VillageResources set rCount=rCount+@odun*0.75 where vID=@vID and rID=1
		Update VillageResources set rCount=rCount+@kil*0.75 where vID=@vID and rID=2
		Update VillageResources set rCount=rCount+@demir*0.75 where vID=@vID and rID=3
	end
END

GO

-- ===== SQL_TRIGGER AskerKontrol1
CREATE TRIGGER [conquest].[AskerKontrol1] ON [conquest].[SaldiriOrdu] 
AFTER UPDATE,DELETE
AS 
BEGIN    
		MERGE INTO VillageUnits
   USING (
	Select vu.vID,vu.uID,ISNULL(ss.Toplam,0) as Toplam from (Select s.vID,so.uID,SUM(so.uCount)as Toplam 
		from SaldiriIslem s inner join SaldiriOrdu so on so.islemID=s.islemID 
		group by s.vID,so.uID) ss right join VillageUnits vu on vu.vID=ss.vID and vu.uID=ss.uID 
	) AS source
      ON VillageUnits.vID = source.vID and VillageUnits.uID = source.uID
WHEN MATCHED THEN
   UPDATE 
      SET ouCount = source.Toplam;    
END
GO

-- ===== SQL_TRIGGER islemSureAyarla

CREATE TRIGGER [dbo].[islemSureAyarla] ON [dbo].[BinaIslem] 
AFTER DELETE
AS 
BEGIN
	Declare @vID int,@endtime datetime,@kil float,@odun float,@demir float,@sure time,@islemID int
	Select @vID=vID,@endtime=endtime,@kil=kil,@odun=odun,@demir=demir,@islemID=islemID from DELETED
	if @endtime>GETDATE()
	begin
	set @sure = left(right(convert(varchar,dateadd(second,DATEDIFF(s,GETDATE(),@endtime),'01/01/1901 0:0:0.000'),121),12),8)
	Update BinaIslem set endtime=endtime-@sure where vID=@vID and islemID>@islemID
	Update VillageResources set rCount=rCount+@odun*0.75 where vID=@vID and rID=1
	Update VillageResources set rCount=rCount+@kil*0.75 where vID=@vID and rID=2
	Update VillageResources set rCount=rCount+@demir*0.75 where vID=@vID and rID=3
	end
END

GO

-- ===== SQL_TRIGGER MerchantAyarla
CREATE TRIGGER MerchantAyarla ON MarketIslem 
AFTER DELETE,INSERT
AS 
BEGIN
	DECLARE @Islem as char(1);
	DECLARE @vID int,@mCount int;
    SET @Islem = 
            CASE
                WHEN EXISTS(SELECT * FROM INSERTED) THEN 'I' -- Kayıt eklenmiş.
                ELSE 'D' -- Kayıt Silinmiş.       
            END
    
    IF (@Islem ='I') 
    begin
		Select @vID=vID,@mCount=mCount from INSERTED
		Update VillageMerchants set omCount+=@mCount where vID=@vID
    end
    
    ELSE
    begin
		Select @vID=vID,@mCount=mCount from DELETED
		Update VillageMerchants set omCount-=@mCount where vID=@vID
    end
END
GO

-- ===== SQL_TRIGGER SaldiriOrduKontrol
CREATE TRIGGER [conquest].[SaldiriOrduKontrol] ON [conquest].[SaldiriIslem] 
AFTER DELETE,INSERT
AS 
BEGIN
	DECLARE @Islem as char(1);
	DECLARE @islemID int,@i int;
    SET @Islem = 
            CASE
                WHEN EXISTS(SELECT * FROM INSERTED) THEN 'I' -- Kayıt eklenmiş.
                ELSE 'D' -- Kayıt Silinmiş.       
            END
    
    IF (@Islem ='I') 
    begin
		Select @islemID=islemID from INSERTED
		set @i = 1
		while(@i<8)
		begin
			Insert into SaldiriOrdu Values(@islemID,@i,0)
			set @i=@i+1
		end
    end
    
    ELSE
    begin
		Select @islemID=islemID from DELETED
		Delete from SaldiriOrdu where islemID=@islemID
    end
END
GO

-- ===== SQL_TRIGGER SaldiriRaporKontrol
CREATE TRIGGER SaldiriRaporKontrol ON SaldiriRapor 
AFTER DELETE,INSERT
AS 
BEGIN
	DECLARE @Islem as char(1);
	DECLARE @reportID int,@i int;
    SET @Islem = 
            CASE
                WHEN EXISTS(SELECT * FROM INSERTED) THEN 'I' -- Kayıt eklenmiş.
                ELSE 'D' -- Kayıt Silinmiş.       
            END
    
    IF (@Islem ='I') 
    begin
		Select @reportID=reportID from INSERTED
		set @i = 1
		while(@i<8)
		begin
			Insert into RaporOrdu Values(@reportID,@i,0,0,0,0)
			set @i=@i+1
		end
    end
    
    ELSE
    begin
		Select @reportID=reportID from DELETED
		Delete from RaporOrdu where reportID=@reportID
    end
END
GO

-- ===== SQL_TRIGGER villagePointUpdate
CREATE TRIGGER [dbo].[villagePointUpdate] ON [dbo].[VillageBuildings] 
AFTER INSERT,DELETE,UPDATE
AS 
BEGIN
MERGE INTO Villages
   USING (
          select vb.vıD,SUM(p.Point) as Puan
 from VillageBuildings vb INNER JOIN Buildings b on b.bID=vb.bID 
	INNER JOIN BuildingPoints p on p.bID=b.bID where p.bLevel=vb.bLevel group by vb.vID
         ) AS source
      ON Villages.vID = source.vID
WHEN MATCHED THEN
   UPDATE 
      SET vPoint = source.Puan;
      
MERGE INTO VillageMerchants
   USING (
          select vb.vID,b.Merchants 
	from VillageBuildings vb INNER JOIN 
		MarketMerchants b on b.bLevel=vb.bLevel and vb.bID=12
         ) AS source
      ON VillageMerchants.vID = source.vID
WHEN MATCHED THEN
   UPDATE 
      SET mCount = source.Merchants;
      
Declare @vID int
Select @vID=vID from INSERTED
Update VillageBuildings set buildable=1 where vID=@vID and bID not in (select distinct b.bID from BuildingRequirement b inner join VillageBuildings v on v.bID=b.RequireID
	where b.RequireLevel>v.bLevel and v.vID=@vID)
Update VillageBuildings set buildable=0 where vID=@vID and bID in (select distinct b.bID from BuildingRequirement b inner join VillageBuildings v on v.bID=b.RequireID
	where b.RequireLevel>v.bLevel and v.vID=@vID)
END
GO

-- ===== SQL_TRIGGER villagePopulationUpdate
CREATE TRIGGER villagePopulationUpdate ON VillageUnits 
AFTER INSERT,DELETE,UPDATE
AS 
BEGIN
MERGE INTO Villages
   USING (
          Select s.vID,SUM(s.pop) as pop
	from (Select vu.vID,vu.uCount*u.uPopulation as pop from VillageUnits vu inner join Units u on vu.uID=u.uID) s 
	group by s.vID
         ) AS source
      ON Villages.vID = source.vID
WHEN MATCHED THEN
   UPDATE 
      SET vPopulation = source.pop;
      
END
GO
