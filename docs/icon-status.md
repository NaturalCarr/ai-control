# Icon Status

The dark header shows a 40-pixel excavator beside **Services**. Drag the header to move the window. Minimize and close both hide the manager in the notification area. Double-click the tray icon to restore it. The app and tray icons use the same artwork with a colored background. The source image is `src/excavator.png`; transparent pixels show the current status color.

The overall icon follows the most urgent service state:

- Red when a managed service crashes or reports a startup failure.
- Yellow while any managed service is starting or restarting.
- Green when no service is starting or in a crashed state.

The build script generates `ai-control.ico` from the PNG and embeds it in `ai-control.exe`. The build also embeds the PNG for the tray colors at runtime. The current artwork is an AI-generated rendition created for this project. Rebuild with `build.bat` after changing the artwork.
