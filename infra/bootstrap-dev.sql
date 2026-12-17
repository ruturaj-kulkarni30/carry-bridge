-- Run in SSMS as the Entra admin on the new Azure database. No drops or seed data.
SET XACT_ABORT ON;
IF DB_NAME() <> N'CarryBridgeDev' THROW 50001, 'Select CarryBridgeDev first.', 1;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.Accounts',N'U') IS NULL
BEGIN
  CREATE TABLE dbo.Accounts (
    Id uniqueidentifier NOT NULL PRIMARY KEY,
    GoogleSubject nvarchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Name nvarchar(200) NOT NULL, Email nvarchar(320) NOT NULL,
    CreatedAt datetimeoffset NOT NULL, LastLoginAt datetimeoffset NOT NULL
  );
  CREATE UNIQUE INDEX IX_Accounts_GoogleSubject ON dbo.Accounts(GoogleSubject);
END;

IF OBJECT_ID(N'dbo.Trips', N'U') IS NULL
CREATE TABLE dbo.Trips (
  Id uniqueidentifier PRIMARY KEY, AccountId uniqueidentifier NOT NULL REFERENCES dbo.Accounts(Id) ON DELETE CASCADE,
  OriginCity nvarchar(100) NOT NULL, OriginCountry nvarchar(100) NOT NULL, DestinationCity nvarchar(100) NOT NULL, DestinationCountry nvarchar(100) NOT NULL,
  TravelDate date NOT NULL, Kg decimal(8,2) NOT NULL, Rate decimal(12,2) NOT NULL, Currency nvarchar(3) NOT NULL);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Trips') AND name='IX_Trips_AccountId')
  CREATE INDEX IX_Trips_AccountId ON dbo.Trips(AccountId);

IF OBJECT_ID(N'dbo.Bookings',N'U') IS NULL BEGIN
  CREATE TABLE dbo.Bookings(Id uniqueidentifier PRIMARY KEY,TripId uniqueidentifier NOT NULL REFERENCES dbo.Trips(Id) ON DELETE CASCADE,
    RequesterId uniqueidentifier NOT NULL REFERENCES dbo.Accounts(Id),Kg decimal(8,2) NOT NULL,Status nvarchar(10) NOT NULL,Reason nvarchar(500) NULL);
  CREATE INDEX IX_Bookings_TripId ON dbo.Bookings(TripId);
  CREATE INDEX IX_Bookings_RequesterId ON dbo.Bookings(RequesterId);
END;
IF COL_LENGTH('dbo.Bookings','Items') IS NULL ALTER TABLE dbo.Bookings ADD Items nvarchar(1000) NULL;
IF OBJECT_ID(N'dbo.BookingMessages',N'U') IS NULL BEGIN
  CREATE TABLE dbo.BookingMessages(Id bigint IDENTITY PRIMARY KEY,BookingId uniqueidentifier NOT NULL REFERENCES dbo.Bookings(Id) ON DELETE CASCADE,
    FromOwner bit NOT NULL, Body nvarchar(2000) NOT NULL,SentAt datetimeoffset NOT NULL);
  CREATE INDEX IX_Messages_Booking ON dbo.BookingMessages(BookingId);
END;

IF DATABASE_PRINCIPAL_ID(N'cb-dev-jeaij7ywh7exw') IS NULL
  CREATE USER [cb-dev-jeaij7ywh7exw] FROM EXTERNAL PROVIDER;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name=N'cb-dev-jeaij7ywh7exw' AND type='E')
  THROW 50002, 'Unexpected identity. Check the existing database user.', 1;
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.Accounts TO [cb-dev-jeaij7ywh7exw];
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.Trips TO [cb-dev-jeaij7ywh7exw];
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.Bookings TO [cb-dev-jeaij7ywh7exw];
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.BookingMessages TO [cb-dev-jeaij7ywh7exw];
COMMIT;
SELECT name FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo');
SELECT name,CONVERT(uniqueidentifier,sid) AS ObjectId FROM sys.database_principals WHERE name=N'cb-dev-jeaij7ywh7exw';
