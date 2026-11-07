-- Adds the dry latex kind (จอกขาว, จอกแห้ง, จอกเหลือง, ก้อนขาว, ก้อนแห้ง, ก้อนเหลือง, เส้นขาว, เส้นแห้ง) to every bill.
-- The server does this by itself when it starts (DatabaseSchema.Upgrade in DryLatexTypes.cs);
-- run this by hand only if the server log shows SRV-03 (e.g. the database user can't ALTER tables).
-- Old bills keep NULL and show as "ไม่ระบุ" in reports.
ALTER TABLE latexapp.drylatexsum ADD COLUMN DryLatexType VARCHAR(20) NULL;
