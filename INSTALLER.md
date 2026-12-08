# יצירת קובץ התקנה (Instalador) ל-Windows

קובץ `YouTubeDownloader.iss` הוא סקריפט עבור [Inno Setup](https://jrsoftware.org/is.php) — כלי חינמי ליצירת קובצי התקנה ל-Windows.

## שלבים ליצירת instalador

1. התקן את Inno Setup מ-: https://jrsoftware.org/is.php
2. ודא שפרסמת את הפרויקט לתיקייה `publish`:
   ```powershell
   dotnet publish -c Release -r win-x64 --self-contained false -o publish
   ```
3. פתח את `YouTubeDownloader.iss` ב-Inno Setup Compiler.
4. לחץ על **Compile** ליצירת קובץ ה-Setup ב-`installer\YouTubeDownloader_Setup.exe`.

## דרישות במכונת היעד

- .NET 8 Runtime מותקן (מכיוון שמשתמשים ב-`--self-contained false`)
  - ניתן להוריד מ-: https://dotnet.microsoft.com/download/dotnet/8.0
- לחלופין, לפרסום נייח ללא תלות ב-Runtime השתמש ב-`--self-contained true` (הקובץ יהיה גדול יותר).

## הערה לגבי yt-dlp ו-ffmpeg

- מנוע ההורדה `yt-dlp.exe` מורד אוטומטית בפעם הראשונה שהתוכנה רצה.
- להורדה באיכות מיטבית וליצירת קובץ MP3 מומלץ להתקין `ffmpeg` בנפרד ולהוסיף אותו ל-Path של המערכת.
