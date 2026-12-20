"""Set the anonymous app row in the new, local audit database before guests connect."""
import argparse, sqlite3, sys
p = argparse.ArgumentParser(); p.add_argument('db'); p.add_argument('--capacity', type=int, default=60)
a = p.parse_args()
if not 2 <= a.capacity <= 250:
    sys.exit('capacity: 2..250')
with sqlite3.connect(a.db) as db:
    cols = [r[1] for r in db.execute("pragma table_info(app_settings)")]
    if not cols:
        sys.exit('no app_settings table: start red-luxon-native once so Luxon creates the database, then stop it')
    per_game, total = a.capacity + 1, max(250, (a.capacity + 1) * 4)
    if db.execute("select 1 from app_settings where appid='unknown'").fetchone():
        db.execute("update app_settings set auth_mode=0, max_peers=?, max_peers_per_game=? where appid='unknown'", (total, per_game))
    else:
        db.execute("insert into app_settings (appid, auth_mode, max_peers, max_peers_per_game) values ('unknown', 0, ?, ?)", (total, per_game))
    db.commit()
    print('app_settings:', db.execute("select appid, auth_mode, max_peers, max_peers_per_game from app_settings").fetchall())
