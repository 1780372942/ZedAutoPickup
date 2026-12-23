#if GAME
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
namespace ZedAutoPickup;

internal static partial class Desk
{
    // Only references to the current game's live textures. The panel never copies,
    // edits, unloads, or changes the filtering of a texture it does not own.
    sealed class Icon
    {
        internal readonly Texture2D Texture;
        internal readonly Rect UV;
        internal readonly float Aspect;
        internal Icon(Texture2D texture,Rect uv)
        {
            Texture=texture;UV=uv;
            Aspect=(texture.width*uv.width)/(texture.height*uv.height);
        }
    }
    static readonly Dictionary<int,Icon> pictures=new();
    static readonly Type registry=R.Find("ModSpriteRegistry","Assembly-CSharp");
    static int pictureVersion=-1;
    static bool warnedIcon;
    static Texture2D FromGame(string path)
    {
        return Resources.Load(path,Il2CppType.Of<Texture2D>())?.TryCast<Texture2D>();
    }
    static Icon GameArt(PickItem item)
    {
        var path=item.ArtPath;
        var texture=FromGame(path);
        Rect uv=new Rect(0,0,1,1);
        if(texture==null && path.StartsWith("sprites/items/liquid/"))
            texture=FromGame("sprites/items/liquid/defaultliquid");
        if(texture==null || texture.height<=0 || texture.width<=0)return null;
        // The stock inventory views use only one slice of these sheets.
        if(path.StartsWith("sprites/items/backpack/") || path.StartsWith("sprites/character/humanfacemask/"))
            uv=new Rect(0,0,.5f,1);
        if(path.StartsWith("sprites/character/human/"))
        {
            if(texture.width!=64||texture.height!=96)return null;
            uv=new Rect(0,.5f,.5f,1f/3f);
        }
        return new Icon(texture,uv);
    }
    static Icon RegisteredArt(int id)
    {
        // Existing registered art takes priority. Only ask for a generated
        // inventory view when the resource and both existing caches miss.
        Sprite sprite=null;
        if(registry!=null)
        {
            sprite=R.Call(registry,"GetMain",id) as Sprite;
            if(sprite==null)sprite=R.Call(registry,"TryGet",id,"MainBody") as Sprite;
        }
        if(sprite==null)
        {
            var cache=R.Opt(itemManager,"_itemSpriteCache");
            if(cache!=null && R.Call(cache,"ContainsKey",id) is true)
                sprite=R.Call(cache,"get_Item",id) as Sprite;
        }
        if(sprite==null && book.Manager!=null)
            sprite=R.Call(book.Manager,"GetItemSprite",id) as Sprite;
        if(sprite==null)return null;
        var texture=sprite.texture;
        if(texture==null||texture.height<=0||texture.width<=0||sprite.packed)return null;
        var rect=sprite.rect;
        if(rect.width<=0||rect.height<=0||rect.x<0||rect.y<0||
           rect.x+rect.width>texture.width||rect.y+rect.height>texture.height)return null;
        return new Icon(texture,new Rect(rect.x/texture.width,rect.y/texture.height,
                                         rect.width/texture.width,rect.height/texture.height));
    }
    static Icon Picture(PickItem item)
    {
        if(item==null)return null;
        if(pictureVersion!=book.Version){pictures.Clear();pictureVersion=book.Version;}
        if(pictures.TryGetValue(item.Id,out var saved) && (saved==null||saved.Texture!=null))return saved;
        try
        {
            var result=item.ArtPath!=null?GameArt(item):null;
            result??=RegisteredArt(item.Id);
            return pictures[item.Id]=result;
        }
        catch(Exception e)
        {
            if(!warnedIcon){Plugin.DebugLog("图标暂时不可用 #"+item.Id+" "+e.GetBaseException().Message);warnedIcon=true;}
            return pictures[item.Id]=null;
        }
    }
    static bool PictureAt(PickItem item,float x,float y,float w,float h)
    {
        if(Event.current.type!=EventType.Repaint)return false;
        var picture=Picture(item);
        if(picture==null)return false;
        float width=Math.Min(w,h*picture.Aspect),height=width/picture.Aspect;
        var rect=Box(x+(w-width)/2,y+(h-height)/2,width,height);
        // The generated IMGUI interop implementation of DrawTextureWithTexCoords
        // builds an unsafe draw-argument struct on this game build. Use only the
        // native two-parameter DrawTexture call, with a clip for sprite sheets.
        Rect uv=picture.UV;
        if(uv.width==1 && uv.height==1)GUI.DrawTexture(rect,picture.Texture);
        else
        {
            float tw=rect.width/uv.width,th=rect.height/uv.height;
            GUI.BeginClip(rect);
            try
            {
                GUI.DrawTexture(new Rect(-uv.x*tw,(uv.y+uv.height-1)*th,tw,th),picture.Texture);
            }
            finally{GUI.EndClip();}
        }
        return true;
    }
}
#endif
