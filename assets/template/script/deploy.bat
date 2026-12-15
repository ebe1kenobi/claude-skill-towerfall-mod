@echo off

echo =================================
echo =       DEPLOY RELEASE          =
echo =================================

< NUL call config.bat

rem Le dossier du mod ET le dossier parasite que "dotnet build" publie sous le nom
rem du projet : deux dossiers au meme "name" = le jeu ne demarre plus.
rmdir /S /Q %TOWERFALL_THIS_MODULE_PATH%
rmdir /S /Q %TOWERFALL_THIS_MODULE_AUTO_PATH%

xcopy /E /S /Y %REPO_RELEASE_PATH%* %TOWERFALL_MODS_PATH%
