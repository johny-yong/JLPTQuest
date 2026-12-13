using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace StoryStage
{
    public sealed partial class StoryPlayer
    {
        RectTransform screen,safe,world,castLayer,panel,replyBox,top,tag;
        RawImage backdrop;
        Texture2D gradient;
        Image curtain, dim, rule;
        TMP_Text body,sub,nameplate,chapter;
        CanvasGroup buttons;
        CanvasScaler scaler;
        Rect lastSafe;
        int width,height;
        float reveal;
        readonly List<Button> replies=new List<Button>();
        readonly List<RectTransform> replyRects=new List<RectTransform>();
        static RectTransform Box(Transform parent,string title)
        {
            var rect=(RectTransform)new GameObject(title,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            Bounds(rect,0,0,1,1);
            return rect;
        }
        static void Bounds(RectTransform rect,float x,float y,float right,float upper)
        {
            rect.anchorMin=new Vector2(x,y);rect.anchorMax=new Vector2(right,upper);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        static Image Pic(Transform parent,string title,Sprite sprite,Color color)
        {
            var view=Box(parent,title).gameObject.AddComponent<Image>();
            view.sprite=sprite;view.color=color;view.raycastTarget=false;
            if(sprite && sprite.border!=Vector4.zero) view.type=Image.Type.Sliced;
            return view;
        }
        TMP_Text Label(Transform parent,string title,string text,float size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.Center,bool heading=false)
        {
            var t=Box(parent,title).gameObject.AddComponent<TextMeshProUGUI>();
            var font=heading && skin.title?skin.title:skin.body;
            if(font)t.font=font;
            t.fontSize=size;
            t.enableAutoSizing=true;
            t.fontSizeMin=size*.64f;t.fontSizeMax=size;
            t.alignment=alignment;t.color=color;t.text=text;
            t.raycastTarget=false;
            t.overflowMode=TextOverflowModes.Truncate;
            return t;
        }
        Button Click(Image image,UnityEngine.Events.UnityAction handler)
        {
            image.raycastTarget=true;
            var b=image.gameObject.AddComponent<Button>();
            b.targetGraphic=image;b.onClick.AddListener(handler);
            var colors=b.colors;colors.highlightedColor=new Color(.95f,.95f,1);
            colors.pressedColor=new Color(.73f,.73f,.78f);colors.fadeDuration=.08f;
            b.colors=colors;
            return b;
        }
        AudioSource Channel(float volume,bool loop=false)
        {
            var s=gameObject.AddComponent<AudioSource>();s.playOnAwake=false;s.volume=volume;s.loop=loop;return s;
        }
        void Build()
        {
            var canvas=GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30000;
            scaler=GetComponent<CanvasScaler>();
            screen=(RectTransform)transform;
            voice=Channel(host.effects);fx=Channel(host.effects);
            music=Channel(0,true);spare=Channel(0,true);ambience=Channel(0,true);
            var blocker=Pic(screen,"Stage",null,host.overlay?new Color(0,0,0,.25f):skin.panelColor);
            Click(blocker,()=>{if(typing)typing=false;});
            world=Box(screen,"World");
            backdrop=Box(world,"Backdrop").gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget=false;
            SetBackground(Story.background);
            dim=Pic(world,"Ink wash",null,new Color(.025f,.046f,.09f,.20f));
            castLayer=Box(world,"Cast");
            gradient=new Texture2D(1,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<64;i++)
            {
                float y=i/63f;
                gradient.SetPixel(0,i,new Color(.023f,.042f,.085f,Mathf.Clamp01(Mathf.Pow(1-y,3)*1.37f+Mathf.Pow(y,7)*1.06f)));
            }
            gradient.Apply();
            var wash=Box(screen,"Vignette").gameObject.AddComponent<RawImage>();
            wash.texture=gradient;wash.raycastTarget=false;
            safe=Box(screen,"Safe area");
            top=Box(safe,"Top");
            chapter=Label(top,"Chapter",Story.title,27,skin.accent,TextAlignmentOptions.MidlineLeft,true);
            chapter.characterSpacing=4;
            Bounds(chapter.rectTransform,0,.08f,.79f,.92f);
            var close=Pic(top,"Close",skin.button,new Color(.045f,.065f,.11f,.87f));
            Bounds(close.rectTransform,.82f,0,1,1);
            Label(close.transform,"Close label","Close",22,skin.textColor);
            Click(close,()=>Close());
            panel=Pic(safe,"Dialogue",skin.panel,skin.panelColor).rectTransform;
            rule=Pic(panel,"Foil",null,skin.accent);
            Bounds(rule.rectTransform,.02f,.986f,.98f,.993f);
            tag=Pic(panel,"Speaker",skin.button,skin.accent).rectTransform;
            nameplate=Label(tag,"Name","",28,new Color32(26,24,34,255),TextAlignmentOptions.Center,true);
            nameplate.fontStyle=FontStyles.Bold;
            Bounds(nameplate.rectTransform,.05f,.04f,.95f,.96f);
            body=Label(panel,"Dialogue text","",37,skin.textColor,TextAlignmentOptions.MidlineLeft);
            sub=Label(panel,"Translation","",25,skin.accent,TextAlignmentOptions.MidlineLeft);
            replyBox=Box(safe,"Replies");
            buttons=replyBox.gameObject.AddComponent<CanvasGroup>();
            curtain=Pic(screen,"Fade",null,Color.clear);
            Layout();
        }
        void SetBackground(Texture2D texture)
        {
            backdrop.texture=texture;backdrop.enabled=texture!=null && !host.overlay;
            Crop();
        }
        void Crop()
        {
            if(!backdrop || !backdrop.texture)return;
            float ratio=(float)Screen.width/Mathf.Max(1,Screen.height)*backdrop.texture.height/backdrop.texture.width;
            var span=new Vector2(Mathf.Min(1,ratio),Mathf.Min(1,1/ratio));
            backdrop.uvRect=new Rect(Vector2.Scale(Vector2.one-span,new Vector2(.5f,.58f)),span);
        }
        void ClearButtons()
        {
            foreach(var b in replies){b.gameObject.SetActive(false);Destroy(b.gameObject);}
            replies.Clear();replyRects.Clear();
            buttons.alpha=0;buttons.interactable=buttons.blocksRaycasts=false;
        }
        void Display(Beat line,string message,string translation)
        {
            var speaker=line.actor;
            Color tint=speaker?speaker.accent:skin.accent;
            rule.color=tint;
            tag.GetComponent<Image>().color=tint;
            if (skin.icon && !top.Find("Seal"))
            {
                var seal=Pic(top,"Seal",skin.icon,skin.primary);seal.preserveAspect=true;
                if(!string.IsNullOrEmpty(skin.emblem))Label(seal.transform,"Emblem",skin.emblem,24,skin.textColor,TextAlignmentOptions.Center,true);
                Bounds(seal.rectTransform,0,.16f,.062f,.84f);
                Bounds(chapter.rectTransform,.075f,.08f,.81f,.92f);
            }
            nameplate.text=speaker?speaker.displayName:"";
            tag.gameObject.SetActive(speaker);
            chapter.text=(string.IsNullOrWhiteSpace(Current.chapter)?Story.title:Current.chapter).ToUpperInvariant();
            body.maxVisibleCharacters=int.MaxValue;body.text=message;sub.text=translation;
            for(int i=0;i<captions.Count;i++)
            {
                int choice=i;
                var image=Pic(replyBox,"Reply "+(i+1),skin.button,i==0?skin.primary:new Color32(39,51,74,250));
                var b=Click(image,()=>Choose(choice));
                var t=Label(image.transform,"Reply",captions[i],29,skin.textColor);
                Bounds(t.rectTransform,.045f,.045f,.955f,.955f);
                replies.Add(b);replyRects.Add(image.rectTransform);
            }
            Layout();
            Canvas.ForceUpdateCanvases();
            body.ForceMeshUpdate();
            if(body.isTextOverflowing || body.isTextTruncated)Debug.LogWarning("Story Stage · shorten text in "+Current.title+" line "+(LineIndex+1));
            reveal=0;
        }
        void Layout()
        {
            width=Screen.width;height=Screen.height;lastSafe=Screen.safeArea;
            if(width<1 || height<1)return;
            scaler.scaleFactor=Mathf.Max(.1f,Mathf.Min(width,height)/900f);
            Rect area=lastSafe;
            if(area.width<=0 || area.height<=0)area=new Rect(0,0,width,height);
            Bounds(safe,area.xMin/width,area.yMin/height,area.xMax/width,area.yMax/height);
            float ratio=area.width/area.height;
            bool wide=ratio>1.18f;
            float edge=wide?Mathf.Max(.065f,(1-2.00f/ratio)*.5f):.045f;
            int count=Mathf.Max(1,replies.Count);
            int columns=wide?Mathf.Min(count,3):count==1?1:count<=3?1:2;
            int rows=(count+columns-1)/columns;
            float unit=Mathf.Min(.094f,.24f/rows,ratio*.103f);
            float bottom=wide?.038f:.029f;
            float split=bottom+unit*rows;
            float panelH=wide?.211f:Mathf.Clamp(.188f*ratio+.045f,.139f,.232f);
            Bounds(panel,edge,split+.014f,1-edge,split+.014f+panelH);
            float tagWidth=wide?.225f:.35f;
            Bounds(tag,.043f,.859f,.043f+tagWidth,1.14f);
            bool hasTranslation=!string.IsNullOrWhiteSpace(sub.text);
            Bounds(body.rectTransform,.047f,hasTranslation?.29f:.067f,.953f,.865f);
            Bounds(sub.rectTransform,.047f,.03f,.953f,.295f);
            Bounds(replyBox,edge,bottom,1-edge,split);
            for(int i=0;i<replies.Count;i++)
            {
                int col=i%columns,row=i/columns;
                float x=1f/columns, y=1f/rows;
                Bounds(replyRects[i],x*col+.004f,1-y*(row+1)+y*.047f,x*(col+1)-.004f,1-y*row-y*.047f);
            }
            Bounds(top,edge,1-Mathf.Min(.094f,ratio*.112f),1-edge,.983f);
            Bounds(castLayer,area.xMin/width,(area.yMin+area.height*(wide?.205f:.174f))/height,area.xMax/width,(area.yMin+area.height*.922f)/height);
            Crop();
        }
        void Update()
        {
            if(width!=Screen.width||height!=Screen.height||lastSafe!=Screen.safeArea) Layout();
            if(reveal<1)
            {
                reveal=host.reducedMotion?1:Mathf.Min(1,reveal+Time.unscaledDeltaTime*5);
                panel.anchoredPosition=Vector2.down*(16*Mathf.Pow(1-reveal,3));
            }
            TickActors();
        }
    }
}
