//! Measured stock v0.5.4 profile; fixed20ms intent and mass2 impulse response.
#[derive(Clone,Debug)]
pub struct Motor { pub state:[f32;9] }
impl Default for Motor {fn default()->Self{let mut state=[0.;9];state[8]=1.;Self{state}}}
impl Motor {
 pub fn advance(&mut self,input:[f32;2],crouch:bool,sprint:bool,mut dt:f32)->[f32;2]{
  let mut displacement=[0.;2];let s=&mut self.state;
  while dt>0.000001 {let h=dt.min(0.02-s[7]);for k in 0..2{displacement[k]+=s[4+k]*h;}s[7]+=h;dt-=h;
   if s[7]<0.019999{continue;}s[7]=0.;
   let moving=input[0]*input[0]+input[1]*input[1]>0.01;
   if !sprint||crouch||!moving{s[6]=0.;}
   let target=if crouch{1.}else if sprint{2.+3.*s[6]}else{2.};
   if sprint&&!crouch&&moving{s[6]=(s[6]+0.2).min(1.);}
   for k in 0..2{let desired=input[k]*target;s[k]=if s[8]>0.{desired}else{s[k]+(desired-s[k])*0.2};}
   s[8]=if s[0]*s[0]+s[1]*s[1]<=0.01{1.}else{0.};
   for k in 0..2{if s[8]>0.{s[2+k]=0.;s[4+k]=0.;}else{s[2+k]+=(s[k]-s[2+k])*0.2;s[4+k]+=(s[2+k]-s[4+k])*0.5;}}
  }displacement
 }
}
#[cfg(test)]mod tests{use super::*;
 #[test]fn stock_curve_and_partition(){let mut a=Motor::default();let mut b=Motor::default();let mut xa=0.;let mut xb=0.;for i in 0..300{let d=if i<90{[1.,0.]}else if i<180{[-1.,0.]}else{[0.,0.]};xa+=a.advance(d,false,i<60,1./30.)[0];for _ in 0..4{xb+=b.advance(d,false,i<60,1./120.)[0];}assert!((xa-xb).abs()<0.001);assert!((a.state[4]-b.state[4]).abs()<0.001);}assert!(a.state[4].abs()<0.001);}
 #[test]fn measured_walk_speed(){let mut m=Motor::default();for _ in 0..150{m.advance([1.,0.],false,false,1./30.);}assert!((m.state[4]-2.).abs()<0.001);}
}
