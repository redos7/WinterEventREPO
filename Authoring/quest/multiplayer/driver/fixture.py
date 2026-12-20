from pathlib import Path
assert Path('sim').resolve()!=Path('base/Server').resolve()
p=Path('sim/src/world.rs')
s=p.read_text()
code="""
        if let Ok(message)=std::fs::read_to_string("operator.json") {
            let result:Result<()>=(||{
                let host=29001;
                if !self.players.contains_key(&host) {
                    self.join(host, "Quest operator".into())?;
                    self.set_role(host,StageRole::Host)?;
                }
                let command=serde_json::from_str::<QuestCommand>(&message).map_err(|e|e.to_string())?;
                self.action(host,Action::Quest{ command })
            })();
            std::fs::remove_file("operator.json").unwrap();
            std::fs::write("ack.new",result.err().unwrap_or_else(||"ok".into())).unwrap();
            std::fs::rename("ack.new","ack").unwrap();
        }
        for run in self.quest.runs.iter().flatten() {
            if let PuzzleState::Floor { half, lamp, arrived, fell, .. } = &run.state {
                use std::io::Write;
                let mut out=std::fs::OpenOptions::new().append(true).create(true).open("floor-ticks").unwrap();
                writeln!(out,"{} {} {} {} {} {} {} {}",self.tick,run.started,half,lamp.first,lamp.count,arrived,fell[1],lamp.started).unwrap();
            }
        }
        if self.tick%2==0 {
            std::fs::write("snapshot.new",serde_json::to_vec(&self.snapshot()).unwrap()).unwrap();
            std::fs::rename("snapshot.new","snapshot").unwrap();
        }
        if self.tick%5==0 {
            use std::io::Write;
            let mut writer=std::fs::OpenOptions::new().append(true).create(true).open("ticks").unwrap();
            writeln!(writer,"{} {}",self.tick,std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_micros()).unwrap();
        }
"""
a='        self.tick += 1;\n        if self.photos.poll'
assert a in s
p.write_text(s.replace(a,code+a))
