use red_native_world::motor::Motor;
fn main(){let mut m=Motor::default();for i in 0..1200 {let dt=match i%4{0=>1./30.,1=>1./60.,2=>1./144.,_=>1./240.};let d=match (i/100)%4 {0=>[1.,0.],1=>[-1.,0.],2=>[0.,1.],_=>[0.,0.]};let dx=m.advance(d,(i/100)%6==2,(i/100)%6==1,dt);println!("{}",serde_json::json!({"d":dx,"s":m.state}));}}
