# Daily watchlist alerts

Save at least one BEN under **Saved BENs / Watchlists**. Give the list a unique name. Run the CLI on the same machine, as the same desktop user. Watchlists are local and do not sync. The GUI can stay closed. The application does not install a service, send mail or store SMTP credentials.

Desktop users can select the saved list and a single year, then choose **Copy scheduled-check command**. The copied command assumes the matching CLI executable is on PATH; otherwise substitute its full path. The command uses stdout unless you add `--output`. It does not install or run any scheduler. A name containing an apostrophe is quoted for PowerShell on Windows or a POSIX shell on macOS/Linux. A name beginning with `--` uses the explicit `--list=<value>` syntax.

USAC publishes data in batches. **Schedule one daily check.** A successful list refresh is reused for two hours. California directory and budget data refresh after 24 hours. A large list can take a while because the CLI paces filing queries and checks both forms, revisions and FRNs. At 100 BENs it prints a warning. Use `--max-ben` to reject an unexpectedly large list before downloading anything. The default upper bound is 500. No list is silently truncated.

```sh
ERateLookup.Cli --watch --list "Favorites" --fy 2027 --ac-window 14 --max-ben 200 --format text --output digest.txt
ERateLookup.Cli --watch --list "Favorites" --fy 2027 --since 2026-12-01 --format json
```

The default funding year starts July 1. Specify the next year to track upcoming Form 470s. Schedule separate runs and files for different years. Use `--format text` (default), `json` or `csv`. Omit `--output` for stdout. Text emits one line per change, CSV includes a header, and JSON is an array. A quiet successful run replaces the file with empty text, a header, or an empty array. Diagnostics go to stderr.

| Watch exit | Meaning |
| --- | --- |
| 0 | No changes |
| 10 | Digest contains changes |
| 2 | Usage error, including a missing, ambiguous, empty or oversized list |
| 3 | USAC unavailable or invalid response |
| 4 | Other lookup or output failure, including incomplete coverage |

## What counts as a change

- A newly observed certified Form 470 or Form 471, a locally observed 470 revision such as an RFP attachment change, a changed FRN status or a newly observed funded FRN.
- A reported allowable contract date from today through the next 14 calendar days, inclusive. Set `--ac-window` to 0–365. A given application and date are announced once. Check current RFP amendments before acting.
- A newly confirmed California C2 balance with a published available amount. The balance is pre-discount. Only the supported FY2021–2025 and FY2026–2030 cycles have coverage.

The first scheduled run starts at the current delivery position rather than resending old observations; use `--since` to replay retained earlier changes, including those saved before scheduled delivery was installed. The first refresh establishes missing baselines. Existing saved snapshots can already yield changes, and dates already in the window can appear immediately. The first observed C2 balance is a baseline. Observation times describe local detection, not a USAC revision timestamp. Failures produce no partial USAC digest. A later run can recover saved changes even if earlier BENs refreshed successfully. Check the exit code before reading a file left by a previous run.

Scheduled delivery is tracked per list and funding year, independently of **Mark changes read** in the GUI. `--since YYYY-MM-DD` replays retained observations from midnight UTC inclusive. Acknowledged events can be pruned after 90 days and reminders are retained for at least 90 days. The app cannot reconstruct changes between observations. Explicit replays leave scheduled delivery unchanged. Clearing saved history resets delivery tracking.

### Recovering interrupted output

The check saves a pending batch before writing. After an interrupted delivery, the next standard run retries that batch first, even if watchlist membership has since changed. Refresh limits apply to the following new check. It uses the same delivery IDs, even if a process stopped after output reached the consumer. File replacement is atomic. For stdout and downstream automation, use the delivery ID to ignore repeats. JSON calls the field `deliveryId`, CSV calls it `DeliveryId`, and text puts it last. Run another check after a retry for newer observations. Avoid running two instances of the same check at once.

## Windows Task Scheduler

In PowerShell, adapt the executable location, list and FY, then run once as the desktop user. The wrapper treats exit 10 as success for Task Scheduler. Verify that the executable is in the extracted CLI folder.

```powershell
$folder = Join-Path $HOME 'ERateLookup'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
@'
& "$HOME\ERateLookup\ERateLookup.Cli.exe" --watch --list "Favorites" --fy 2027 --output "$HOME\ERateLookup\digest.txt"
if ($LASTEXITCODE -in 0,10) { exit 0 }
exit $LASTEXITCODE
'@ | Set-Content -Path "$folder\watch.ps1"
$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -File "' + $folder + '\watch.ps1"')
$trigger = New-ScheduledTaskTrigger -Daily -At 7am
Register-ScheduledTask -TaskName 'E-rate daily check' -Action $action -Trigger $trigger
```

## macOS launchd

Place the executable and its supporting files in `~/ERateLookup`. Run the following in Terminal. The user agent runs at 7 a.m. local time.

```sh
mkdir -p "$HOME/Library/LaunchAgents"
plist="$HOME/Library/LaunchAgents/org.example.erate-watch.plist"
cat > "$plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>Label</key><string>org.example.erate-watch</string>
<key>ProgramArguments</key><array>
<string>$HOME/ERateLookup/ERateLookup.Cli</string>
<string>--watch</string><string>--list</string><string>Favorites</string>
<string>--fy</string><string>2027</string>
<string>--output</string><string>$HOME/ERateLookup/digest.txt</string>
</array>
<key>StartCalendarInterval</key><dict>
<key>Hour</key><integer>7</integer><key>Minute</key><integer>0</integer>
</dict>
<key>StandardErrorPath</key><string>$HOME/ERateLookup/watch.log</string>
</dict></plist>
EOF
plutil -lint "$plist" && launchctl bootstrap "gui/$(id -u)" "$plist"
```

## Linux cron or systemd

Choose one scheduler. For cron, put this line in your user crontab with `crontab -e`.

```cron
0 7 * * * "$HOME/ERateLookup/ERateLookup.Cli" --watch --list "Favorites" --fy 2027 --output "$HOME/ERateLookup/digest.txt" || test "$?" -eq 10
```

For a user systemd timer, run these commands after extracting the CLI to `~/ERateLookup`.

```sh
mkdir -p "$HOME/.config/systemd/user"
cat > "$HOME/.config/systemd/user/erate-watch.service" <<'EOF'
[Unit]
Description=Refresh the E-rate watchlist
[Service]
Type=oneshot
ExecStart=%h/ERateLookup/ERateLookup.Cli --watch --list "Favorites" --fy 2027 --output %h/ERateLookup/digest.txt
SuccessExitStatus=10
EOF
cat > "$HOME/.config/systemd/user/erate-watch.timer" <<'EOF'
[Unit]
Description=Daily E-rate watchlist check
[Timer]
OnCalendar=*-*-* 07:00:00
Persistent=true
[Install]
WantedBy=timers.target
EOF
systemctl --user daemon-reload
systemctl --user enable --now erate-watch.timer
```

## Email yourself with your own mail tool

If you already have a configured `mail` command, replace the scheduled command with a script like this one. Set `ALERT_EMAIL` in your scheduler environment. A failed mail delivery leaves the local file available to resend.

```sh
#!/bin/sh
: "${ALERT_EMAIL:?Set your own email address}"
file="$HOME/ERateLookup/digest.txt"
"$HOME/ERateLookup/ERateLookup.Cli" --watch --list "Favorites" --fy 2027 --output "$file"
result=$?
case "$result" in
  10) mail -s "Daily E-rate changes" "$ALERT_EMAIL" < "$file" ;;
  0) exit 0 ;;
  *) exit "$result" ;;
esac
```
