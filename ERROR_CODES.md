# Error codes

Every problem shows a message box on the phone with a **code**, what happened, basic steps to fix it, and the time.
If the box says **"ปัญหานี้แก้เองไม่ได้ กรุณาติดต่อผู้พัฒนา (contact creator)"**, staff can't fix it themselves: send the creator the code and time.

## How to read a code

| Prefix | Area | Created by | Usually fixable by staff? |
|---|---|---|---|
| `NET-` | Phone ↔ server connection (WiFi, server program closed) | App | Yes |
| `INP-` | Something typed wrong in the form | App **and** server (same codes) | Yes |
| `PRN-` | Thermal printer | Server | Yes |
| `DB-`  | MySQL database on the server computer | Server | Sometimes |
| `SRV-` | Bug or setup problem in the server program | Server | No, contact creator |
| `APP-` | Bug inside the phone app | App | No, contact creator |

Where they're defined:
- App: [DryLatexFrontend/AppErrors.cs](DryLatexFrontend/AppErrors.cs) (`NET`, `APP`, `INP`)
- Server: [DryLatexBackend/DryLatexBackend/AppErrors.cs](DryLatexBackend/DryLatexBackend/AppErrors.cs) (`PRN`, `DB`, `INP`, `SRV`)

To add a new code, add it to the right list in one of those files and add a row here.

## Where problems are logged

Every error the **server** sees (PRN, DB, INP, SRV) is written to
`logs/errors-YYYY-MM-DD.log` next to `DryLatexBackend.dll` (on the shop PC, where `install-service.bat` puts the server:
`C:\DryLatexServer\logs`): time, code, which request, and the full technical detail.
If the server won't start at all, Windows also records why in Event Viewer > Windows Logs > Application.
When staff report a code + time, open that day's file and search for the code.

Every **print job** is also written to `logs/printer-YYYY-MM-DD.log` in the same folder, also when it works: which bill,
every connection attempt, how many bytes the printer confirmed, and how long each step took. `#12` is the same job on every line:

```
10:32:05.100  #12 start   new bill ลูกค้า: จอกขาว 97.5kg x 57.25 = 5581.88, 6/4, 2 copies, 74070 bytes
10:32:05.310  #12 connect 192.168.1.250:9100 attempt 1/4 failed: ConnectionRefused
10:32:10.020  #12 printed queue 0ms, connect 1420ms, send 3100ms, close 400ms (printer closed)
```

| In the log | Means |
|---|---|
| `ConnectionRefused` | printer is on, but still occupied by another connection |
| `timed out` / `HostUnreachable` when connecting | printer off, not on the WiFi, or its IP changed |
| `ConnectionReset` | the printer hung up |
| `PRN-02 timed out, 16384 of 37035 bytes confirmed` | the printer stopped taking data: no paper, cover open or WiFi gone |
| `(printer left it open)` on every job | normal for some printers; set `CloseWaitMs` lower so bills don't wait for it |
| `start` with no other line for that `#` | the server stopped in the middle of that job |
| a second file `printer-YYYY-MM-DD-2.log` | lines written while another program (Word, Excel) had the first file locked |

`printed` means the printer has received the whole receipt. It can't see whether paper really came out.

`NET-` and `APP-` errors happen on the phone before anything reaches the server, so they are **not** in that file.
The message box shows the time; for `APP-`/`NET-03` it also shows a short technical detail line for the creator.

### The บันทึกปัญหา tab on the tablet

Every problem shown on the tablet (except `INP-` typing mistakes) also goes into the **บันทึกปัญหา** tab
(`errorlog.json` in the app's own folder). While it has problems, the tab title turns red with a count, e.g. **บันทึกปัญหา (2)**.

Problems leave the list by themselves once the app sees they are gone, and the red count goes with them:

| Codes | Cleared when |
|---|---|
| `NET-01`, `NET-02`, `DB-01`, `DB-02`, `SRV-03` | any call to the server works again |
| `PRN-01`, `PRN-02`, `PRN-03` | a bill prints, or the server reports the printer online |
| `DB-04` | the bill list is loaded again |
| everything else (`NET-03`, `DB-03`, `DB-05`, `SRV-01`, `APP-01`) | only by pressing **ล้างบันทึก**, because a person has to look at it |

So nobody has to press anything, the app re-checks server and printer problems every 20 seconds while they are in the list
([DryLatexFrontend/ProblemWatcher.cs](DryLatexFrontend/ProblemWatcher.cs), using `GET api/Prices/today` and `GET api/Print/printer-status`).

---

## NET: phone ↔ server

| Code | Meaning | Basic troubleshooting | Contact creator |
|---|---|---|---|
| NET-01 | The phone can't reach the server at all | Phone on the shop WiFi (not mobile data) · server computer on (the server service starts by itself about 3 min after Windows starts) · if still failing, restart the server computer and wait 3 min · if it happened while printing, wait 1 min, then **check the bill list before pressing print again** (the bill may still get printed and saved) | If it keeps happening: the server computer's IP may have changed (app expects `192.168.1.181`, set in `DryLatexFrontend/Api.cs`). Give that PC a fixed IP in the router |
| NET-02 | The server didn't answer in time (20s, or 70s for printing) | **Check the bill list before pressing print again**, the bill may already be saved/printed · check WiFi signal · restart the server computer if frequent | If frequent |
| NET-03 | The server answered with something the app doesn't understand | Try once more | **Yes**. Usually the app and server are different versions, or another program is using port 5205 |

## INP: wrong input

Checked on the phone first (instant), and again on the server (so bad data can never reach the database or the receipt).
Numbers must be digits with at most one `.`. A comma is rejected, so `12,5` is never read as `125`.

| Code | Meaning | Fix |
|---|---|---|
| INP-01 | Weight empty, not a number, or ≤ 0 | Type a number > 0, e.g. `125.5` |
| INP-02 | Bucket deduction (หักถัง/เข่ง) not a number | Number ≥ 0, or leave empty for 0 |
| INP-03 | Deduction (หัก) empty or not a number | Number ≥ 0 (type `0` if none) |
| INP-04 | Price empty, not a number, or ≤ 0 (on a bill, or in the ราคายางวันนี้ popup: the box names the type) | Number > 0, e.g. `45.50`. In the price popup a box can also be left empty (no price for that type) |
| INP-05 | Net weight (weight − bucket − deduct) is 0 or negative | Check the two deductions are smaller than the weight |
| INP-06 | Split (แบ่ง) is not ไม่แบ่ง / 6/4 / 5/5 | Pick one of the three (server only; the app's picker prevents it) |
| INP-07 | The server couldn't read the request at all | Fill every field and retry. If it keeps happening, contact creator (app/server version mismatch) |
| INP-08 | A ขี้ยาง bill has no kind chosen (จอกขาว, จอกแห้ง, จอกเหลือง, ก้อนขาว, ก้อนแห้ง, ก้อนเหลือง, เส้นขาว, เส้นแห้ง) | Pick the kind in "ชนิดขี้ยาง". Old bills edited from today's list need it picked once |
| INP-09 | Bad date range in ประวัติบิล (start after end, or more than 1 year) | Fix the dates; use several shorter ranges for more than a year |

## PRN: printer

| Code | Meaning | Basic troubleshooting | Contact creator |
|---|---|---|---|
| PRN-01 | Couldn't connect to the printer (tried 4 times) | Printer on · printer connected to shop WiFi · turn printer off 10s, on, wait 30s, retry. Check `http://192.168.1.181:5205/api/Print/printer-status` in a browser | If still offline: the printer's IP may have changed (server expects `192.168.1.250`, set in `appsettings.json` → `Printer:Host`). Give the printer a fixed IP |
| PRN-02 | Connection dropped in the middle of printing, or the printer took no data for 15s | Paper not empty · cover closed · throw away every receipt from this try, complete or not · retry | If frequent |
| PRN-03 | Waited 20s for the previous print job to finish | Wait for the printer to finish · if it's stuck, check paper/cover and power-cycle it · retry | If frequent |

When printing fails:
- **New bill (ปริ้น button):** nothing is saved yet, so it's safe to press print again.
- **Edited bill (บันทึกและปริ้น):** the edit **is** saved, only the print failed. Press บันทึกและปริ้น again to reprint.

If every bill (or every split bill) gives PRN-02 although the printer works, it can't confirm what it received or is too slow: set
`ConfirmDelivery` to `false` in `appsettings.json` → `Printer` on the shop PC. It works at once, no restart: the next bill's `start` line
in the log must say `ConfirmDelivery off`. If it doesn't, the file has a typo; fix it before restarting, or the server won't start.
The server then says "printed" as soon as Windows has the receipt, so a receipt that never comes out is no longer noticed.

Make the same change in the project's `appsettings.json` too: the next `install-service.bat` run replaces the one on the shop PC.

## DB: database

| Code | Meaning | Basic troubleshooting | Contact creator |
|---|---|---|---|
| DB-01 | The server can't connect to MySQL (MySQL error 1042). When printing, the app asks first whether to print at the last price it knows | Server computer on · restart it and wait 3 min · retry · if printed anyway, write the bill down (it will show DB-05) | If it continues after a restart: the MySQL service isn't starting |
| DB-02 | MySQL refused the login or the database name is wrong (1044/1045/1049) | — | **Yes**. Check `appsettings.Local.json` → `ConnectionStrings:LatexDb` matches the MySQL user/password |
| DB-03 | Any other database error | Try once | **Yes**. Details are in the log file |
| DB-04 | The bill doesn't exist any more (deleted from another phone) | Go back to the bill list so it reloads | No |
| DB-05 | **The receipt was printed but the bill was NOT saved** (any failure after printing) | **Do not print again.** Write the bill down (name, weight, price) · check the server computer | **Yes**. The log line has the full bill details (`detail:`) so it can be re-entered |

## SRV: server program

| Code | Meaning | Contact creator |
|---|---|---|
| SRV-01 | Unexpected error inside the server | **Yes**. Full stack trace is in the log file |
| SRV-02 | Server can't start: `appsettings.Local.json` (database connection) is missing. Phones will show NET-01 | **Yes**. Copy `appsettings.Local.example.json` to `appsettings.Local.json` next to `DryLatexBackend.dll` and fill in the password |
| SRV-03 | The database is missing a column or table this version needs (MySQL error 1054 / 1146): `drylatexsum.DryLatexType` or the `dailyprice` table. The server adds them by itself on start; this means that failed (often: the database user isn't allowed to ALTER / CREATE tables) | **Yes**. Check the log for the startup SRV-03 line, then run `Database/001-add-dry-latex-type.sql` and `Database/002-add-daily-price.sql` (in `DryLatexBackend/DryLatexBackend`) in MySQL and restart the server computer (or the `DryLatexServer` service) |

## APP: phone app

| Code | Meaning | Contact creator |
|---|---|---|
| APP-01 | Unexpected error inside the app (the box shows the error type and message) | **Yes**. Close and reopen the app first |
