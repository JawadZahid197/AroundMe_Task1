SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users (
    UserId int IDENTITY PRIMARY KEY, FullName nvarchar(100) NOT NULL,
    Username nvarchar(80) NOT NULL UNIQUE, Email nvarchar(256) NOT NULL UNIQUE,
    PasswordHash nvarchar(256) NOT NULL, CreatedAt datetime2 DEFAULT SYSUTCDATETIME()
);
IF OBJECT_ID('dbo.Categories','U') IS NULL
CREATE TABLE dbo.Categories (
    CategoryId int IDENTITY PRIMARY KEY, CategoryName nvarchar(100) NOT NULL UNIQUE
);
IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
INSERT INTO dbo.Categories (CategoryName) VALUES ('Cafe'),('Study Spot'),('Restaurant'),('Park'),('Shopping'),('Other');
IF OBJECT_ID('dbo.Places','U') IS NULL
BEGIN
    CREATE TABLE dbo.Places (
        PlaceId int IDENTITY PRIMARY KEY, UserId int NOT NULL REFERENCES dbo.Users(UserId),
        CategoryId int NOT NULL REFERENCES dbo.Categories(CategoryId),
        PlaceName nvarchar(150) NOT NULL, Description nvarchar(1000) NOT NULL,
        Location nvarchar(250) NOT NULL, ImagePath nvarchar(400),
        CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_Places_Category ON dbo.Places(CategoryId,CreatedAt);
END;
IF OBJECT_ID('dbo.Likes','U') IS NULL
CREATE TABLE dbo.Likes (
    PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId), PRIMARY KEY(PlaceId,UserId)
);
IF OBJECT_ID('dbo.PlaceSaves','U') IS NULL
CREATE TABLE dbo.PlaceSaves (
    PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId), PRIMARY KEY(PlaceId,UserId)
);
IF OBJECT_ID('dbo.PlaceComments','U') IS NULL
CREATE TABLE dbo.PlaceComments (
    CommentId int IDENTITY PRIMARY KEY, PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId), Body nvarchar(500) NOT NULL
);
COMMIT;
