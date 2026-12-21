@echo off
setlocal
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64
if errorlevel 1 exit /b 1
cd /d "%~1"
cl /nologo /LD /GL /MT /O1 /guard:cf /GS /DNDEBUG /DSQLITE_DEFAULT_FOREIGN_KEYS=1 /DSQLITE_DQS=0 /DSQLITE_ENABLE_COLUMN_METADATA /DSQLITE_ENABLE_FTS3 /DSQLITE_ENABLE_FTS3_PARENTHESIS /DSQLITE_ENABLE_FTS4 /DSQLITE_ENABLE_FTS5 /DSQLITE_ENABLE_GEOPOLY /DSQLITE_ENABLE_MATH_FUNCTIONS /DSQLITE_ENABLE_PREUPDATE_HOOK /DSQLITE_ENABLE_RTREE /DSQLITE_ENABLE_SESSION /DSQLITE_ENABLE_SNAPSHOT /DSQLITE_LIKE_DOESNT_MATCH_BLOBS sqlite-amalgamation-3530400\sqlite3.c package-stubs.c package-original.res /link /MANIFEST:NO /guard:cf /DEF:sqlite.def /LTCG /OUT:o2/e_sqlite3.dll /PGD:o2/sqlite.pgd /GENPROFILE
if errorlevel 1 exit /b 1
copy /Y "%VCToolsInstallDir%bin\Hostx64\x64\pgort140.dll" o2\
if errorlevel 1 exit /b 1
python -X utf8 -B "%~2\openspec/changes/archive/2026-12-05-evaluate-native-sqlite-size\check-interop.py" o2/e_sqlite3.dll train.db seed "%~2\tests\smoke" >seed.json
if errorlevel 1 exit /b 1
python -X utf8 -B "%~2\openspec/changes/archive/2026-12-05-evaluate-native-sqlite-size\check-interop.py" o2/e_sqlite3.dll train.db reopen "%~2\tests\smoke" >reopen.json
if errorlevel 1 exit /b 1
dir o2\*.pgc
cl /nologo /LD /GL /MT /O1 /guard:cf /GS /DNDEBUG /DSQLITE_DEFAULT_FOREIGN_KEYS=1 /DSQLITE_DQS=0 /DSQLITE_ENABLE_COLUMN_METADATA /DSQLITE_ENABLE_FTS3 /DSQLITE_ENABLE_FTS3_PARENTHESIS /DSQLITE_ENABLE_FTS4 /DSQLITE_ENABLE_FTS5 /DSQLITE_ENABLE_GEOPOLY /DSQLITE_ENABLE_MATH_FUNCTIONS /DSQLITE_ENABLE_PREUPDATE_HOOK /DSQLITE_ENABLE_RTREE /DSQLITE_ENABLE_SESSION /DSQLITE_ENABLE_SNAPSHOT /DSQLITE_LIKE_DOESNT_MATCH_BLOBS sqlite-amalgamation-3530400\sqlite3.c package-stubs.c package-original.res /link /MANIFEST:NO /guard:cf /DEF:sqlite.def /LTCG /OUT:o2/e_sqlite3.dll /PGD:o2/sqlite.pgd /USEPROFILE
if errorlevel 1 exit /b 1
dumpbin /headers /loadconfig /exports /dependents o2\e_sqlite3.dll >profile.txt
