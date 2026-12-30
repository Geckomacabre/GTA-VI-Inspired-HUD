@echo off
rem bin\preview.exe: the offline preview tool. bin\vimap.dll: the same renderer for the game (static runtime: no VC++ redistributable needed).
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
if not exist bin mkdir bin
if not exist bin\dll mkdir bin\dll
cl /nologo /O2 /EHsc /W3 /D_CRT_SECURE_NO_WARNINGS /Fobin\ preview.cpp vimap.cpp /Fe:bin\preview.exe || exit /b 1
cl /nologo /O2 /EHsc /W3 /MT /LD /DVIMAP_DLL /D_CRT_SECURE_NO_WARNINGS /Fobin\dll\ vimap.cpp /Fe:bin\vimap.dll /link /NOLOGO /IMPLIB:bin\dll\vimap.lib || exit /b 1
