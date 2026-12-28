@echo off
rem Starts ComfyUI when it is not running, then the drawing server. Close the window to stop the server.
if "%COMFY_ROOT%"=="" if exist "%~dp0..\comfy-root.txt" set /p COMFY_ROOT=<"%~dp0..\comfy-root.txt"
if "%COMFY_ROOT%"=="" (echo Set COMFY_ROOT to the ComfyUI folder, or write it in tools\comfy-root.txt & pause & exit /b 1)
curl -s -m 3 -o nul http://127.0.0.1:8188/system_stats || start "ComfyUI" /min /d "%COMFY_ROOT%" python_embeded\python.exe -s ComfyUI\main.py --windows-standalone-build --listen 127.0.0.1 --port 8188
cd /d %~dp0..\..
python tools\draw_server\server.py
pause
