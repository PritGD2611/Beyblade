# Display system guide

Open Settings → Display settings. Use left/right controls to select mode, resolution, refresh, monitor, frame pacing and framing. Apply dangerous changes, then Keep or Revert; the verified candidate expires after 15 seconds. Reset restores safe native borderless defaults. F11 requests a window/borderless toggle; native Alt+Enter is observed by the manager. Recover at launch using `-reset-display` (without explicit screen override arguments).

## Engineering

`DisplaySettingsManager` owns engine display and pacing mutations. `Actual` is observed, `Chosen` is the normalized pending request, `Confirmed` is the last verified/accepted configuration. Do not read the request as evidence of a change. Startup completes the saved display transaction before creating the HUD; non-display settings do not reapply geometry. `DisplayPersistence` stores the versioned confirmed record independently of the profile schema. Existing profile fields remain migration inputs. QA/CLI isolation is explicit. See `CONTRACTS.md` and `WINDOWS_DISPLAY.md`.

For new UI pages, use the safe central content area with full-bleed background, the shared adaptive scaler, flexible layout groups, and scrolling for content that cannot fit. Test actual physical text and hit targets at 1024×576, 1280×720, 1280×1024, portrait and 32:9, including 125% accessibility. Keep focus navigation and reachability when a layout changes. Bind model previews to their real RawImage so the render texture tracks its actual pixel rect. Camera framing is presentation-only; never feed display aspect into simulation.

For diagnosis, inspect `DISPLAY request`, `DISPLAY verified` and status lines in Player.log. Compare actual mode/dimensions/refresh against the OS window observation (the observer cannot establish exclusive mode by itself). Test native modes in standalone, not Editor GameView. The layout matrix rejects engine-size mismatches; the explicit virtual GameView tests supplement unavailable native sizes without claiming OS behavior.

Render scale remains a read-only observation of the active URP asset. Existing graphics/VFX quality settings are retained; a new render scale control would require a safe isolated pipeline asset design.
