-- Daily price for each type of rubber (the 8 ขี้ยาง kinds + ยางแผ่น).
-- The server creates this by itself when it starts (DatabaseSchema.Upgrade in DryLatexTypes.cs);
-- run this by hand only if the server log shows SRV-03 (e.g. the database user can't CREATE tables).
--   Price        = the first price set that day
--   ChangedPrice = the latest change later that day (the price used from then on), NULL if never changed
--   Remark       = every change with its time, e.g. "changed at 10:32 (33.00); changed at 14:05 (34.00)"
-- The server deletes rows older than 7 days each time prices are saved.
CREATE TABLE IF NOT EXISTS latexapp.dailyprice (
    PriceDate DATE NOT NULL,
    LatexType VARCHAR(20) NOT NULL,
    Price DECIMAL(10,2) NOT NULL,
    ChangedPrice DECIMAL(10,2) NULL,
    Remark VARCHAR(500) NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (PriceDate, LatexType)
) DEFAULT CHARSET = utf8mb4;
