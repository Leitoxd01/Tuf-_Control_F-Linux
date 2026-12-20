// SPDX-License-Identifier: GPL-3.0-only
#![forbid(unsafe_code)]
mod backups;
use std::io::{self, BufRead, Write};
use std::{fs,path::{Path,PathBuf},os::unix::fs::MetadataExt,process::{Command,Stdio},time::{Instant,Duration},thread::sleep};

fn read(path:impl AsRef<Path>)->String {fs::read_to_string(path).unwrap_or_default().trim().to_owned()}
fn dirs(path:&str)->Vec<PathBuf>{
 let mut d:Vec<_>=fs::read_dir(path).into_iter().flatten().flatten().map(|e|e.path()).collect();
 d.sort();d
}
fn temp(s:&str)->String{
 match s.parse::<i32>() {Ok(v) if (-40000..=150000).contains(&v)=>format!("{:.1} °C",v as f64/1000.),_=>"—".into()}
}
fn number(s:String,unit:&str)->String{match s.parse::<u32>(){Ok(n)=>format!("{n}{unit}"),_=>"—".into()}}
fn turbo(intel:&str,generic:&str)->&'static str{
 match (intel,generic){("0",_)|("","1")=>"Activo",("1",_)|("","0")=>"Inactivo",_=>"—"}
}
fn snapshot()->String{
 let mut data=vec!["—".to_string();18];
 for p in dirs("/sys/class/hwmon"){
 match read(p.join("name")).as_str(){
 "coretemp"|"k10temp"=>data[0]=temp(&read(p.join("temp1_input"))),
 "asus"=>for n in 1..=2{
 let i=match read(p.join(format!("fan{n}_label"))).as_str(){"cpu_fan"=>1,"gpu_fan"=>2,_=>continue};
 data[i]=number(read(p.join(format!("fan{n}_input")))," RPM");
 },
 "nvme"=>{let t=temp(&read(p.join("temp1_input")));if data[3]=="—"{data[3]=t}else{data[3].push_str(&format!("  /  {t}"));}},
 _=>()
 }}
 data[4]=read("/sys/firmware/acpi/platform_profile");
 data[5]=turbo(&read("/sys/devices/system/cpu/intel_pstate/no_turbo"),&read("/sys/devices/system/cpu/cpufreq/boost")).into();
 for p in dirs("/sys/class/power_supply"){
 match read(p.join("type")).as_str(){
 "Battery" if p.file_name().unwrap().to_string_lossy().starts_with("BAT")=>{
 if data[13]!="—" {continue;}
 data[13]=read(p.join("status"));
 data[14]=p.join("charge_control_end_threshold").is_file().to_string();
 data[6]=number(read(p.join("capacity"))," %");
 data[7]=number(read(p.join("charge_control_end_threshold"))," %");
 },
 "Mains"=>data[8]=match read(p.join("online")).as_str(){"1"=>"Conectado","0"=>"Batería",_=>"—"}.into(),
 _=>()
 }}
 for p in dirs("/sys/class/drm"){
 let name=p.file_name().unwrap().to_string_lossy();
 if name.starts_with("card")&&!name.contains('-')&&read(p.join("device/vendor"))=="0x10de"{
 data[9]=read(p.join("device/power/runtime_status"));
 }}
 data[10]=number(read("/sys/class/leds/asus::kbd_backlight/brightness")," / 3");
 data[11]=read("/sys/class/dmi/id/product_name");
 data[12]=read("/sys/firmware/acpi/platform_profile_choices");
 data[15]=read("/sys/devices/system/cpu/cpu0/cpufreq/scaling_driver");
 data[16]=read("/etc/tuf-control/boost.state");
 data[17]=if Path::new("/sys/devices/system/cpu/intel_pstate/no_turbo").exists(){"intel"}else{"generic"}.into();
 for v in &mut data{v.retain(|c|!c.is_control());if v.is_empty(){*v="—".into()}}
 data.join("\t")
}
const HELPER:&str="/usr/local/libexec/tuf-control-helper";
fn trusted(path:&str)->bool{
 Path::new(path).ancestors().all(|p|fs::symlink_metadata(p).is_ok_and(|m|m.uid()==0&&m.mode()&0o022==0&&!m.is_symlink()&&(p!=Path::new(path)||m.is_file()&&m.mode()&0o111!=0)))
}
fn plan<'a>(args:&[&'a str])->Option<Vec<&'a str>>{
 let a="/usr/bin/asusctl";
 Some(match *args{
 ["profile",p @ ("LowPower"|"Balanced"|"Performance"|"Quiet"|"Custom")]=>vec![a,"profile","set",p],
 ["brightness",v @ ("off"|"low"|"med"|"high")]=>vec![a,"leds","set",v],
 ["rgb",mode,color] if color.len()==6&&color.bytes().all(|c|c.is_ascii_hexdigit())=>match mode{
 "static"|"pulse"=>vec![a,"aura","effect",mode,"-c",color],
 "breathe"=>vec![a,"aura","effect",mode,"--colour",color,"--colour2","000000","--speed","med"],
 "rainbow-cycle"=>vec![a,"aura","effect",mode,"--speed","med"],
 "rainbow-wave"=>vec![a,"aura","effect",mode,"--direction","left","--speed","med"],
 _=>return None},
 ["turbo",v @ ("on"|"off")]=>vec!["/usr/bin/pkexec",HELPER,"turbo",v],
 ["battery",v] if v.bytes().all(|c|c.is_ascii_digit())&&v.parse::<u8>().is_ok_and(|n|(40..=100).contains(&n)&&n.to_string()==v)=>vec!["/usr/bin/pkexec",HELPER,"battery",v],
 _=>return None})
}
fn apply(args: &[&str])->&'static str{
 let Some(cmd)=plan(&args) else{return "Solicitud inválida"};
 let auth=cmd[0]=="/usr/bin/pkexec";
 if auth&&(!trusted(cmd[0])||!trusted(HELPER)||!trusted("/usr/local/bin/tuf-control-boost")){return "Revisa instalación, propietario y permisos del auxiliar de TUF Control"}
 let Ok(mut child)=Command::new(cmd[0]).env("PATH","/usr/bin:/bin").env_remove("BASH_ENV").env_remove("ENV").args(&cmd[1..]).stdin(Stdio::null()).stdout(Stdio::null()).spawn() else{return "Falta asusctl o pkexec"};
 let start=Instant::now();
 loop{match child.try_wait(){
 Ok(Some(s))=>return match (s.code(),auth){
    (Some(0),_)=>"Comando completado",
    (Some(126),true)=>"Autorización cancelada",
    (Some(127),true)=>"No se pudo obtener autorización",
    _=>"Cambio rechazado o no compatible. Revisa la terminal"
 },
 Ok(None) if start.elapsed()<Duration::from_secs(if auth{120}else{15})=>sleep(Duration::from_millis(80)),
 _=>{let _=child.kill();let _=child.wait();return "Sin respuesta. Verifica el estado"}
 }}
}
fn main(){
 let arg=std::env::args().nth(1);
 match arg.as_deref(){
 Some("--backup"|"--list"|"--read-backup")=>{if let Err(e)=backups::run(&std::env::args().skip(1).collect::<Vec<_>>()){eprintln!("Copias: {e}");std::process::exit(1)}},
 Some("--serve") => {
    // One read per request. No polling thread and no write commands on this channel.
    let mut input = io::stdin().lock();
    let mut output = io::stdout().lock();
    loop {
        let mut request = String::new();
        if input.read_line(&mut request).is_err() || request != "read\n" {break;}
        if writeln!(output, "v2\t{}", snapshot()).and_then(|_|output.flush()).is_err(){break;}
    }
 },
 Some("--snapshot")=>println!("{}",snapshot()),
 Some("--apply")=>{
    let args:Vec<_>=std::env::args().skip(2).collect();
    let result=apply(&args.iter().map(String::as_str).collect::<Vec<_>>());
    if result!="Comando completado"{eprintln!("{result}");std::process::exit(1)}
 },
 None=>{for (k,v) in ["CPU","Ventilador CPU","Ventilador GPU","SSD","Perfil","Turbo","Batería","Límite","Alimentación","NVIDIA","Teclado","Modelo","Perfiles"].iter().zip(snapshot().split('\t')){println!("{k}: {v}")}},
 _=>std::process::exit(2)
 }}
#[cfg(test)]
mod tests{
 use super::*;
 #[test]fn protocol(){let line=snapshot();assert_eq!(line.split('\t').count(),18);assert!(!line.contains('\n'))}
 #[test]fn untrusted(){assert!(!trusted("/tmp"));assert!(!trusted("/tmp/tuf-missing"))}
 #[test]fn limits(){for i in 0..=255{assert_eq!(plan(&["battery",&i.to_string()]).is_some(),(40..=100).contains(&i))}}
 #[test]fn invalid(){for s in ["turbo ON","turbo off extra","battery 080","battery +80","rgb static abcdef0","rgb pulse 123;56","profile ../x","brightness 4","shell ls"]{assert!(plan(&s.split_whitespace().collect::<Vec<_>>()).is_none())}}
 #[test]fn commands(){assert_eq!(plan(&["turbo","off"]).unwrap(),["/usr/bin/pkexec",HELPER,"turbo","off"]);assert_eq!(plan(&["rgb","static","aBC012"]).unwrap()[5],"aBC012")}
 #[test]fn sensors(){assert_eq!(turbo("0","0"),"Activo");assert_eq!(turbo("","0"),"Inactivo");assert_eq!(temp("45850"),"45.9 °C");assert_eq!(temp(""),"—")}
}
