"""Run from the project root. No live database required."""
import sqlite3
import tempfile
import sys
import json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from import_gmod import convert
from Server.monitor import backup

db = sqlite3.connect(":memory:")
db.executescript("""
CREATE TABLE rdu_service(serial INTEGER PRIMARY KEY AUTOINCREMENT, account TEXT, callsign, appearance,
 flights, jobs_won, platform, corridor, grade, retry, paid_seconds, profession, uniform, badge, officer);
INSERT INTO rdu_service VALUES(7,'100','Вега',2,16,5,1,0,6,0,250,4,2,0,1);
CREATE TABLE rdu_training(serial, job, points, skill);
INSERT INTO rdu_training VALUES(7,4,6,2);
CREATE TABLE rdu_spending(owner,item);
INSERT INTO rdu_spending VALUES(7,2);
CREATE TABLE rdu_garrison(id,escort,relay,rescue,cells,parts,previous,note);
INSERT INTO rdu_garrison VALUES(1,-1,0,1,2,6,'repair','Смена');
CREATE TABLE playerpdata(infoid,value);
INSERT INTO playerpdata VALUES('100[rdu_barracks]','1'),('100[rdu_cabin_color]','3');
CREATE TABLE rdu_credits(issuer,recipient,created,amount);
INSERT INTO rdu_credits VALUES(7,9,10000,25);
CREATE TABLE rdu_ledger(recipient,amount,created,description,id,spending);
INSERT INTO rdu_ledger VALUES(7,300,123,'оклад',1,0),(7,-240,234,'форма',2,1),(7,25,345,'перевод',3,1);
""")
a = convert(db, 12345)
p = a["People"]["100"]
assert a["Next"] == 8 and a["Officers"] == ["100"] and a["Stock"] == [2,6]
assert p["Balance"] == 85 and p["Owned"] == [2] and p["Spent"] == 25
assert p["Bunk"] and p["Light"] == 2 and p["Skill"][4] == 2 and p["Practice"][4] == 6
with tempfile.TemporaryDirectory() as temp:
    folder = Path(temp)
    dst = folder / "copies"
    (folder/"rayon-a.json").write_text(json.dumps(a))
    (folder/"rayon-b.json").write_text("{")
    backup(folder, dst)
    assert json.loads(next(dst.glob("*.json")).read_text()) == a
print("OK • импорт и выбор целой резервной копии")
