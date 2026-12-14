using System;
using UnityEngine;
namespace UnityEngine {
 class Obj { public static implicit operator bool(Obj obj)=>obj!=null; }
 class Camera:Obj { public int cullingMask; }
 class Texture:Obj { public int width=4096,height=4096; }
 class Material:Obj {public Texture mainTexture;}
 class Collection:Obj {}
 class Definition {public Material material,materialInst;}
 class Sprite:Obj {public Collection Collection;public Definition Current=new();public Definition GetCurrentSpriteDef()=>Current;}
 class Renderer:Obj {
  public bool enabled=true; public int layer=9, writes, reads;
  public Material sharedMaterial;public Texture current; public Renderer gameObject=>this;
  public void GetPropertyBlock(Block b){reads++;b.value=current;}
  public void SetPropertyBlock(Block b){writes++;current=b.value;}
 }
 class Block {
  public Texture value;
  public void SetTexture(int id, Texture t)=>value=t;
  public Texture GetTexture(int id)=>value;
 }
 static class Shader {public static int PropertyToID(string s)=>1;}
 static class Time {public static float deltaTime=.02f;}
 static class Mathf {public static int FloorToInt(float v)=>(int)Math.Floor(v);public static float Min(float a,float b)=>Math.Min(a,b);}
}
namespace KO.HollowKnight8 {
 static class Plugin {internal static Local8Runtime Self=new();}
 class Local8Runtime:Obj {
  public Local8Runtime Enabled=>this;public bool Value=true,Active=true;
  public Local8Runtime Session=>this;public PlayerSlot Primary=new();public PlayerSlot[] Players=>new[]{Primary};
  public Local8Runtime Data=>this;public int MPCharge,MPReserve,maxMP=99,commits;
  public void Commit(PlayerSlot p)=>commits++;
 }
 class PlayerSlot {
  public PlayerSlot Hero=>this;public PlayerSlot cState=>this;public PlayerSlot Vitals=>this;
  public int Index,Soul,Reserve,MaxSoul=99,LastReserve=-1;
  public float ReserveClock;
  public bool Alive=true,Ready=true,Reviving,focusing,controlReqlinquished,Down,Hazard,SkinApplied=true;
  public Renderer SkinRenderer=new();public Texture SkinTexture=new();
  public System.Collections.Generic.Dictionary<Collection,Texture> SkinAtlases=new(); public Block SkinOriginalProperties=new();
  public Sprite SkinSprite=new();
 }
 static class BossSequenceController {public static bool BoundSoul;}
 static class PlayerContext {public static PlayerSlot Current;}
 internal static partial class SkinBridge {
  static Block block=new();

  static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
  static void Step(PlayerSlot p,int n=50){while(n-->0)SoulReserve.Tick(p);}
  static void Main(){
   var r=Plugin.Self;var p=r.Primary;
   r.MPCharge=70;r.MPReserve=33;
   Step(p,5);Check(r.MPCharge==70,"native grace");
   for(int i=0;i<15;i++){r.MPReserve--;r.MPCharge++;Step(p,3);}
   Check(r.MPCharge==85&&r.MPReserve==18,"double native drain");
   Step(p);Check(p.Soul==99&&r.MPCharge==99&&p.Reserve==4&&r.MPReserve==4&&r.commits==0,"primary fallback");
   r.MPCharge=0;p.focusing=true;Step(p);p.focusing=false;
   BossSequenceController.BoundSoul=true;Step(p);BossSequenceController.BoundSoul=false;
   p.Alive=false;Step(p);p.Alive=true;p.Reviving=true;Step(p);p.Reviving=false;
   var other=new PlayerSlot{Index=1,Reserve=22};PlayerContext.Current=other;Step(p);PlayerContext.Current=null;
   Step(other);Check(other.Reserve==0&&other.Soul==22&&r.MPCharge==0&&r.MPReserve==4,"guest isolation or blocked transfer");
   Step(p);Check(r.MPCharge==4&&r.MPReserve==0,"overdraft");
   var cam=new Camera{cullingMask=1<<9};var renderer=p.SkinRenderer;
   var body=new Collection();var gate=new Collection();var slug=new Collection();
   var sprint=new Texture{width=512,height=1024};var unn=new Texture{width=1024,height=1024};
   p.SkinAtlases.Add(body,p.SkinTexture);p.SkinAtlases.Add(gate,sprint);p.SkinAtlases.Add(slug,unn);
   p.SkinSprite.Collection=body;
   for(int i=0;i<120;i++)BeforeRender(cam);
   Check(renderer.writes==1&&renderer.current==p.SkinTexture,"unchanged texture rewritten");
   renderer.current=new();BeforeRender(cam);Check(renderer.writes==2&&renderer.current==p.SkinTexture,"external texture change lost");
   cam.cullingMask=1;BeforeRender(cam);Check(renderer.reads==121,"invisible layer read");
   cam.cullingMask=1<<9;
   var native=new Material{mainTexture=new()};
   renderer.sharedMaterial=native;
   p.SkinSprite.Current.material=new Material{mainTexture=new()};
   p.SkinSprite.Current.materialInst=native;
   for(int i=0;i<100;i++){
    p.SkinSprite.Collection=gate;BeforeRender(cam);Check(renderer.current==sprint,"gate/sprint atlas");
    p.SkinSprite.Collection=slug;BeforeRender(cam);Check(renderer.current==unn,"slug atlas");
    p.SkinSprite.Collection=body;BeforeRender(cam);Check(renderer.current==p.SkinTexture,"walk after warp");
    Check(renderer.sharedMaterial==native,"overwrote tk2d material");
   }
   p.SkinAtlases.Remove(gate);p.SkinSprite.Collection=gate;
   BeforeRender(cam);Check(renderer.current==native.mainTexture,"missing texture ignored active instance");
   p.SkinSprite.Collection=new();p.SkinSprite.Current.materialInst=null;
   BeforeRender(cam);Check(renderer.current==p.SkinSprite.Current.material.mainTexture,"unknown fallback");
   p.SkinSprite.Collection=null;BeforeRender(cam);Check(renderer.current==null,"stale override");
   Check(Compatible(sprint,512,1024)&&!Compatible(sprint,4096,4096)&&!Compatible(new Texture{width=2,height=2},1024,1024),"wrong dimensions");
   Console.WriteLine("PASS reserve priority, limits and ownership, render repair and culling "+Report());
  }
 }
}
