#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GameFoundation.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace GameFoundation.Unity
{
    public sealed class NativeRoomActions
    {
        public Action Back,Create,Join,Reconnect,Ready,Leave,Resume,Forget;
        public Action<string> Select,Chat;
    }
    public sealed class NativeRoomHud
    {
        private readonly NativeUiSurface _ui;
        private string _layout="";
        private Text _notice,_players,_chat,_summary;
        private InputField _input;
        private Button _ready;
        public NativeRoomHud(Font font){_ui=new NativeUiSurface("UnityRoomCanvas",font,true,240);}
        public bool Editing=>_input!=null&&_input.isFocused;
        public void Visible(bool yes){_ui.Visible(yes);if(!yes)_layout="";}
        public void Draw(GuestRoomClient room,string selected,float scale,bool paused,NativeRoomActions actions)
        {
            _ui.Visible(true);NativeUiSurface.TextScale=scale;
            string key=$"{room.HasRoom}:{room.Connected}:{room.Busy}:{room.Phase}:{room.Leaving}:{selected}:{paused}:{Screen.width}:{Screen.height}:{scale}:{NativeUiSurface.Density}:{Screen.safeArea}";
            if(_layout!=key){_layout=key;Build(room,selected,paused,actions);}
            _notice.text=room.Message;
            _notice.color=room.Message==""?NativeUiSurface.Muted:new Color(1,.72f,.48f);
            if(_players!=null)_players.text=PlayerLine(room,"black")+"\n"+PlayerLine(room,"white");
            if(_ready!=null)_ready.GetComponentInChildren<Text>().text=room.PlayerFlag(room.Seat,"ready")?"준비 취소":room.Phase=="finished"?"다시 준비":"준비하기";
            if(_chat!=null)
            {
                var lines=new List<string>();
                if(room.Frame!=null&&room.Frame.TryGetValue("chat",out var history))
                    foreach(Dictionary<string,object> line in (List<object>)history)
                        lines.Add((GuestRoomClient.Text(line,"seat")==room.Seat?"나":"친구")+" · "+GuestRoomClient.Text(line,"text"));
                _chat.text=lines.Count==0?"아직 메시지가 없습니다.":string.Join("\n",lines.GetRange(Math.Max(0,lines.Count-8),Math.Min(8,lines.Count)));
            }
            if(_summary!=null)_summary.text=Summary(room,paused);
        }
        private static string PlayerLine(GuestRoomClient room,string seat)
        {
            if(!room.Players.TryGetValue(seat,out var raw))return (seat==room.Seat?"나":"친구")+" · 참가 대기";
            var player=(Dictionary<string,object>)raw;
            return (seat==room.Seat?"나":"친구")+" · "+ServantsMenuContent.Name(GuestRoomClient.Text(player,"character"))+" · "+(!room.PlayerFlag(seat,"connected")?"연결 끊김":room.PlayerFlag(seat,"ready")?"✓ 준비 완료":"준비 전");
        }
        private static string Summary(GuestRoomClient room,bool paused)
        {
            if(!room.Connected)return room.HasRoom?"연결이 끊겼습니다. 재접속하면 같은 자리로 돌아갑니다.":"연결을 확인하고 다시 시도해 주세요.";
            if(room.Phase=="abandoned")return "친구가 나가 경기가 중단됐습니다. 다시 두 사람이 참가해 준비해 주세요.";
            if(room.Phase=="finished"&&room.Frame!=null)
            {
                var state=(Dictionary<string,object>)((Dictionary<string,object>)room.Frame["game"])["state"];
                string winner=GuestRoomClient.Text(state,"winner"),reason=GuestRoomClient.Text(state,"finish_reason");
                string result=winner==""?"무승부":winner==room.Seat?"승리":"패배";
                var score=(Dictionary<string,object>)room.Frame["score"];string other=room.Seat=="black"?"white":"black";
                return result+" · "+(reason=="timeout"?"시간 종료":"결승 통과")+$" · {Convert.ToDouble(state["time"]):F1}초\n나 {score[room.Seat]} : {score[other]} 친구\n두 사람 모두 다시 준비하면 새 경기를 시작합니다.";
            }
            if(!room.BothConnected)return "친구의 참가·재접속을 기다리는 중입니다.";
            return paused?"이 메뉴를 보는 동안에도 경기는 계속됩니다. 이동 입력은 중립입니다.":"두 사람 모두 준비하면 같은 경주를 시작합니다.";
        }
        private void Build(GuestRoomClient room,string selected,bool paused,NativeRoomActions a)
        {
            var p=_ui.Page(paused?"온라인 경기 메뉴":room.HasRoom?room.Phase=="finished"?"온라인 경기 결과":"친구 대기실":"친구와 경기",a.Back,null,null);
            _notice=_ui.Label(p,"",16);_players=_chat=_summary=null;_ready=null;_input=null;
            if(!room.HasRoom)
            {
                _ui.Label(p,"방 코드 · oci",24,NativeUiSurface.Gold,true);
                _ui.Label(p,"2인 경기입니다. 한 사람이 방을 만들고 친구가 참가한 뒤, 두 사람 모두 준비해 주세요.");
                Characters(p,selected,a.Select,!room.Busy);
                var row=NativeUiSurface.Row(p);
                _ui.Button(row,"방 만들기",a.Create,true).interactable=!room.Busy;
                _ui.Button(row,"참가하기",a.Join).interactable=!room.Busy;
                return;
            }
            if(room.ResumeRejected)
            {
                _ui.Label(p,"이전 방에 복귀하지 못했습니다. 다시 시도하거나 이 탭에 저장한 방 정보를 지우고 참가해 주세요.");
                _ui.Button(p,"재접속 다시 시도",a.Reconnect,true).interactable=!room.Busy;
                _ui.Button(p,"저장한 방 정보 지우기",a.Forget);return;
            }
            _ui.Label(p,"방 코드 · "+room.Code,22,NativeUiSurface.Gold,true);
            _players=_ui.Label(_ui.Card(p),"",18);
            _summary=_ui.Label(p,"",18,NativeUiSurface.Ink,true);
            if(!room.Connected)_ui.Button(p,"같은 자리로 재접속",a.Reconnect,true).interactable=!room.Busy;
            else if(paused&&room.Phase=="playing")_ui.Button(p,"경기로 돌아가기",a.Resume,true).interactable=room.BothConnected;
            else if(room.Phase!="playing")
            {
                Characters(p,selected,a.Select,!room.Leaving);
                _ready=_ui.Button(p,"준비하기",a.Ready,true);_ready.interactable=!room.Leaving;
            }
            _ui.Label(p,"방 채팅",18,NativeUiSurface.Gold,true);_chat=_ui.Label(_ui.Card(p),"",16);_chat.supportRichText=false;
            _input=_ui.Input(p,"친구에게 메시지",200);
            _input.interactable=room.Connected&&!room.Leaving;
            void Send(){string text=_input.text.Trim();if(text.Length==0)return;a.Chat?.Invoke(text);_input.text="";_input.DeactivateInputField();}
            _input.onEndEdit.AddListener(_=>{if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))Send();});
            _ui.Button(p,"전송",Send).interactable=room.Connected&&!room.Leaving;
            _ui.Button(p,"방 나가기",a.Leave).interactable=room.Connected&&!room.Leaving;
        }
        private void Characters(Transform p,string selected,Action<string> choose,bool enabled)
        {
            var row=NativeUiSurface.Row(p);
            for(int i=0;i<ServantsMenuContent.Ids.Length;i++)
            {
                if(i==2&&_ui.Portrait)row=NativeUiSurface.Row(p);
                string id=ServantsMenuContent.Ids[i];_ui.Button(row,ServantsMenuContent.Names[i]+(id==selected?" ✓":""),()=>choose?.Invoke(id),id==selected).interactable=enabled;
            }
            var image=Resources.Load<Texture2D>("SixServants/"+selected+"-run-v1");
            if(image!=null)_ui.PortraitImage(p,image,_ui.Portrait?150:130);
        }
    }
}
#endif
