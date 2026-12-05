using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret {
 internal sealed class FilmPoster:MonoBehaviour {
  Texture2D texture;
  internal void Load(string url){StartCoroutine(Fetch(url));}
  IEnumerator Fetch(string url){
   var task=Task.Run(()=>{try{var req=(HttpWebRequest)WebRequest.Create(url);req.Timeout=10000;req.ReadWriteTimeout=10000;req.AllowAutoRedirect=false;
    using(var response=req.GetResponse())using(var input=response.GetResponseStream())using(var data=new MemoryStream()){
     var block=new byte[8192];int n;while((n=input.Read(block,0,block.Length))>0){if(data.Length+n>2000000)return null;data.Write(block,0,n);}return data.ToArray();}
   }catch{return null;}});
   while(!task.IsCompleted)yield return null;
   var bytes=task.Result;if(bytes==null||!this)yield break;
   texture=new Texture2D(2,2,TextureFormat.RGB24,false);
   if(!texture.LoadImage(bytes)){Destroy(texture);texture=null;yield break;}
   GetComponent<RawImage>().texture=texture;GetComponent<RawImage>().color=Color.white;
  }
  void OnDestroy(){if(texture)Destroy(texture);}
 }
}
