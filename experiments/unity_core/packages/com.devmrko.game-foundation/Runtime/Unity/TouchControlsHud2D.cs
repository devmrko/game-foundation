#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace GameFoundation.Unity
{
    public struct TouchDriveInput { public double Forward,Lateral;public bool SkillPressed,ItemPressed; }
    public sealed class TouchControlsHud2D
    {
        private readonly NativeUiSurface _ui;
        private readonly NativeStick _stick;
        private readonly Button _skill,_item;
        private readonly Text _skillText,_itemText;
        private readonly Image _itemIcon;
        public float ItemPulse;
        public Vector2 InventoryAnchor=>_ui.AnchorOf(_item.transform);
        private bool _skillQueued,_itemQueued;
        public TouchControlsHud2D(Font font)
        {
            _ui=new NativeUiSurface("TouchControlsCanvas",font,false,110);
            var pad=NativeUiSurface.Rect("MovementStick",_ui.Safe);pad.anchorMin=pad.anchorMax=Vector2.zero;pad.pivot=Vector2.zero;pad.anchoredPosition=new Vector2(16,18);pad.sizeDelta=new Vector2(132,132);
            var hit=pad.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,.001f);
            var plate=NativeUiSurface.Rect("StickPlate",pad);plate.anchorMin=plate.anchorMax=new Vector2(.5f,.5f);plate.sizeDelta=new Vector2(112,112);
            var bg=plate.gameObject.AddComponent<Image>();bg.sprite=NativeControlArt.Circle(false);bg.color=new Color(.035f,.10f,.085f,.45f);bg.raycastTarget=false;
            var rim=NativeUiSurface.Rect("StickRim",plate);NativeUiSurface.Stretch(rim);
            var edge=rim.gameObject.AddComponent<Image>();edge.sprite=NativeControlArt.Circle(true);edge.color=new Color(.88f,.91f,.79f,.52f);edge.raycastTarget=false;
            var knob=NativeUiSurface.Rect("Knob",pad);knob.anchorMin=knob.anchorMax=new Vector2(.5f,.5f);knob.sizeDelta=new Vector2(46,46);
            var im=knob.gameObject.AddComponent<Image>();im.sprite=NativeControlArt.Circle(false);im.color=new Color(.95f,.83f,.56f,.88f);im.raycastTarget=false;
            var shine=NativeUiSurface.Rect("KnobRim",knob);NativeUiSurface.Stretch(shine);
            var outline=shine.gameObject.AddComponent<Image>();outline.sprite=NativeControlArt.Circle(true);outline.color=new Color(1,.96f,.8f,.8f);outline.raycastTarget=false;
            _stick=pad.gameObject.AddComponent<NativeStick>();_stick.Knob=knob;_stick.Plate=bg;_stick.Handle=im;
            var actions=NativeUiSurface.Rect("Actions",_ui.Safe);actions.anchorMin=actions.anchorMax=new Vector2(1,0);actions.pivot=new Vector2(1,0);actions.anchoredPosition=new Vector2(-16,18);actions.sizeDelta=new Vector2(168,Mathf.Max(132,100*NativeUiSurface.TextScale));
            NativeUiSurface.Column(actions,0,8);
            _skill=_ui.Button(actions,"A · 능력",()=>_skillQueued=true,true);_skillText=_skill.GetComponentInChildren<Text>();
            _item=_ui.Button(actions,"B · 아이템",()=>_itemQueued=true);_itemText=_item.GetComponentInChildren<Text>();_itemIcon=NativeUiSurface.ButtonIcon(_item,ServantsItemArt.Get(""));
            SetVisible(false);
        }
        public void SetVisible(bool yes){if(!yes)ReleaseAll();_ui.Visible(yes);}
        public void ReleaseAll(){_stick.Release();_skillQueued=_itemQueued=false;}
        public TouchDriveInput PollInput()
        {var result=new TouchDriveInput{Forward=_stick.Value.y,Lateral=_stick.Value.x,SkillPressed=_skillQueued,ItemPressed=_itemQueued};_skillQueued=_itemQueued=false;return result;}
        public void Draw(bool skillReady,double cooldown,bool hasItem,string label,bool needsWater=false,string itemId="")
        {
            SetVisible(true);
            _skillText.fontSize=_itemText.fontSize=Mathf.RoundToInt(18*NativeUiSurface.TextScale);
            var actionRect=(RectTransform)_skill.transform.parent;actionRect.sizeDelta=new Vector2(168,Mathf.Max(132,100*NativeUiSurface.TextScale));
            _skill.interactable=skillReady;_item.interactable=hasItem;
            _skillText.text=skillReady?"A · 능력":cooldown>0?$"{cooldown:F1}초":needsWater?"물 필요":"출발 대기";
            _itemText.text=hasItem?"B · "+ServantsMenuContent.Item(itemId):"B · 비어 있음";
            _itemIcon.sprite=ServantsItemArt.Get(itemId);var outline=_item.GetComponent<Outline>();outline.enabled=ItemPulse>0;outline.effectColor=NativeUiSurface.Gold;
        }
    }
    // Shared smooth control artwork, independent of pixel-art world sprites.
    public static class NativeControlArt
    {
        private static Sprite _disc,_ring;
        public static Sprite Circle(bool ring)
        {
            if(ring&&_ring!=null)return _ring;if(!ring&&_disc!=null)return _disc;
            const int size=128;var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(64,64));float alpha=Mathf.Clamp01(63-d);if(ring)alpha*=Mathf.Clamp01(d-60);pixels[y*size+x]=new Color(1,1,1,alpha);}
            texture.SetPixels(pixels);texture.Apply();var sprite=Sprite.Create(texture,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100);
            if(ring)_ring=sprite;else _disc=sprite;return sprite;
        }
    }
    public sealed class NativeStick:MonoBehaviour,IPointerDownHandler,IDragHandler,IPointerUpHandler
    {
        public RectTransform Knob;
        public Image Plate,Handle;
        public Vector2 Value {get;private set;}
        private int? _owner;
        public void OnPointerDown(PointerEventData e){if(_owner.HasValue)return;_owner=e.pointerId;if(Plate!=null)Plate.color=new Color(.035f,.10f,.085f,.7f);if(Handle!=null)Handle.color=new Color(1,.88f,.62f,1);OnDrag(e);}
        public void OnDrag(PointerEventData e)
        {
            if(_owner!=e.pointerId)return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera,out var p))
            {Value=Vector2.ClampMagnitude((p-((RectTransform)transform).rect.center)/46f,1f);if(Value.magnitude<.16f)Value=Vector2.zero;Knob.anchoredPosition=Value*32f;}
        }
        public void OnPointerUp(PointerEventData e){if(_owner==e.pointerId)Release();}
        private void OnDisable(){Release();}
        public void Release(){_owner=null;Value=Vector2.zero;if(Plate!=null)Plate.color=new Color(.035f,.10f,.085f,.45f);if(Handle!=null)Handle.color=new Color(.95f,.83f,.56f,.88f);if(Knob!=null)Knob.anchoredPosition=Vector2.zero;}
    }
}
#endif
