# Local PV Weather environment

Configured November 12, 2026: `~/Library/Application Support/Pika/weather-env`, using an independent Python 3.12 runtime in `python-runtime-3.12` in the same local directory. Runtime symlinks stay inside that directory; neither the cloud-managed repository .venv nor the Codex cache is needed.

SOLAR_PYTHON points to `~/Library/Application Support/Pika/weather-python`. This launcher clears inherited PYTHONHOME/PYTHONPATH and uses Python's -E flag to isolate the external interpreter from Rhino ScriptEditor.

`~/Library/LaunchAgents/local.pika.python-environment.plist` restores this setting for GUI applications at login. The current Rhino process was configured and recomputed successfully without restarting.

Validation: pinned weather dependencies installed; pip check passed; the current Atlanta-Fulton County EPW produced all 8,760 hours. The actual PV Weather component returned valid output with zero errors and zero warnings. The dependency snapshot and validation JSON are next to the launcher.

The old repository .venv was deleted after verifying the independent local environment on November 12, 2026. setup_python.sh still targets a repository .venv and would recreate it. To maintain this local environment, invoke the local weather-python launcher with `-m pip install -r requirements-solar.txt` from the repository instead.
