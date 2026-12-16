@echo off
rem Starts the PlanForge agent board and opens it in your browser.
rem The board only watches the Claude Code agents; it does not touch the application.
title PlanForge Agent Board
cd /d "%~dp0tools\agent-board"
if not exist node_modules (
  echo Installing the board packages, first run only...
  call npm ci --no-audit --no-fund
)
node server.mjs %*
pause
