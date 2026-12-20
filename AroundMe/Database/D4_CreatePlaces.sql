-- Run in an EMPTY SQL Server database for AroundMeDB (not IdentityDB).
-- Existing local databases should be exported instead if data must be preserved.
CREATE TABLE dbo.Users (
    UserId int IDENTITY PRIMARY KEY,
    FullName nvarchar(150) NOT NULL,
    Username nvarchar(150) NOT NULL UNIQUE,
    Email nvarchar(256) NOT NULL UNIQUE,
    PasswordHash nvarchar(256) NOT NULL
);
CREATE TABLE dbo.Categories (
    CategoryId int IDENTITY PRIMARY KEY,
    CategoryName nvarchar(100) NOT NULL UNIQUE
);
CREATE TABLE dbo.Places (
    PlaceId int IDENTITY PRIMARY KEY,
    UserId int NOT NULL REFERENCES dbo.Users(UserId),
    CategoryId int NOT NULL REFERENCES dbo.Categories(CategoryId),
    PlaceName nvarchar(150) NOT NULL,
    Description nvarchar(1000) NOT NULL,
    Location nvarchar(250) NOT NULL,
    ImagePath nvarchar(500) NULL,
    CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE TABLE dbo.Likes (
    PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId),
    PRIMARY KEY (PlaceId, UserId)
);
INSERT INTO dbo.Categories (CategoryName)
VALUES ('Cafe'), ('Study Spot'), ('Restaurant'), ('Park'), ('Shopping');

IF OBJECT_ID(N'dbo.Bookmarks',N'U') IS NULL
CREATE TABLE dbo.Bookmarks (
    PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId),
    PRIMARY KEY (PlaceId, UserId)
);
IF OBJECT_ID(N'dbo.Comments',N'U') IS NULL
CREATE TABLE dbo.Comments (
    CommentId int IDENTITY PRIMARY KEY,
    PlaceId int NOT NULL REFERENCES dbo.Places(PlaceId),
    UserId int NOT NULL REFERENCES dbo.Users(UserId),
    CommentText nvarchar(500) NOT NULL,
    CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
