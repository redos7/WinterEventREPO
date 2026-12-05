# 2.20.1 ready, deployment held

User correction implemented: Esc → Квест → Фильмы belongs to host; YouTube remains Экран. Operator only camera. Server enforces host for Plex and rejects operator film/show/pause. Runtime visual checked: seven host tabs fit, actual library page and movie on stage screen are shown in films.jpg/playing.jpg.

## Verified
- Server 272 passed, 4 ignored (server-tests.log).
- General integrated real-game regression 10/10 (integrated-final/results.jsonl).
- Plex14/14 assertions: host library, both host tabs, actual movie0691 first frame under30s, advancing picture, decoded audio reaching hall PA, seek120s, pause/resume/stop, operator denial/no Films tab (plex-game.log).
- Bridge13/13 (bridge-runner.log), fetcher unit2/2.
- ci/package.py --build produced dist/StarlightCabaret-2.20.1.zip; packaged DLL equals the tested DLL. Hashes package-verification.json. Tested source HEAD4b6aa29. Do NOT rebuild at later release/evidence commit without re-verifying DLL source stamp; package already built.

## Missing production integration diagnosed
Production native-live/bin/screen_fetcher.py is pre-Plex and screen.json lacks plex_env. Plex itself works: existing server-only credential file obtains586 movie titles, sample NAS file readable. 2.20 world/client support landed but auxiliary service was never deployed. Need both new screen_fetcher.py + plex_library.py, merge plex_env into preserved screen.json, restart service, confirm fresh status.json films. Prepared /tmp/221-deploy-fetcher.py backs up existing files/config, deploys both source scripts and merges env path; contains no credential values. Run only after new zero-player dry-run and parent lifts hold.

## Parent-directed hold
Parent instructed at ~13:20 not to modify deployment while diagnosing Bozya ClientTimeout/no-hello. No production writes/restarts/connections performed by this child; ONLY read-only deploy --dry-run. All gameplay tests use isolated28000 ports and RED Native Test. No publication either. Multiple native send_message updates failed with Native hook relay unavailable, so handoff is durable here.

## Resume release
1. Parent finishes ClientTimeout diagnosis/lifts hold. Branch red/221-plex in this worktree; origin/main was467296a and ancestor of tested fix. Fetch/check before pushing packaged release commit, then watch CI and public archive link/hash per release skill.
2. Zero-player backend dry-run then deploy: world /tmp/red-220-physics-resume-target/release/red-native-world (also Server/target/release), adapter /tmp/red-shop-adapter-build/red-luxon-native unchanged, map Server/data/cabaret.json unchanged. Label plex-221, capacity60 tick-budget5000. Use native-server/deploy_backend.py.
3. Run /tmp/221-deploy-fetcher.py at no players; it records Release/221/fetcher-deploy.json and verifies nonempty live library. Existing .env is used server-only, never print/copy it into repository.
4. Run /tmp/221-release-live-smoke.py. It uses existing /tmp/220-final-smoke/PropsSmoke.dll in a unique temporary room, preserves existing room names (including Новогодний движ), closes/deletes only its own test room. Requires zero connections. Output dir workspace/tmp/221-release. Previous smoke requiring empty rooms was adapted.
5. Verify installed hashes/progress/map and report public link, client update required, live library count. Do not claim published/deployed until done.

Prepared scripts are task-specific /tmp artifacts; copy/adapt them if needed. Existing release skill must gain explicit fetcher deployment verification so this omission cannot recur.
