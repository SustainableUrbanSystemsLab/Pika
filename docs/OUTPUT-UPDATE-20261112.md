# Output update deployment — November 12, 2026

The Select Inverter Design output changes were copied from Pika-work into this repository, including both compatibility components, the updated example and checks.

PV AC Calculator now has five outputs, with month and energy combined in Monthly AC Energy. Select PV Layout includes Analysis Faces as its third output. Existing component instances retain the old ports; after restarting Rhino, place new instances from the toolbar and reconnect by port name.

Grasshopper's Pika.ghlink now points to `build/pika-20261112-143023-2a63a229` in this repository. The previously referenced build is retained unchanged for rollback. Rhino was running during deployment; the change takes effect on its next restart. No running document was altered.

The earlier INTEGRATION-20261112.md is a historical audit; this note supersedes its next-load path. The supplied build record reports 138 layout/inverter and 43 geometry checks passed. Deployment verified file hashes, not a fresh Rhino solve.

Backup and detailed manifest: `/Users/igayeon/Documents/ChatGPT/Building GH template/integration-output-update-20261112`.
