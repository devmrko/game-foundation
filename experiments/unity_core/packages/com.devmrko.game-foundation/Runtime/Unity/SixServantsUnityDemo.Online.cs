#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GameFoundation.Core;
using UnityEngine;
namespace GameFoundation.Unity
{
    public sealed partial class SixServantsUnityDemo
    {
        private GuestRoomClient _room;
        private JsonRoomTransport _transport;
        private NativeRoomHud _roomHud;
        private NativeRoomActions _roomActions;
        private Dictionary<string,object> _onlineView;
        private bool _onlineMode,_awaitingExit,_hadSnapshot;
        private int _onlineRound=-1;
        private string _onlineSeat="",_previousItem="";
        private double _previousOpening;
        private float _onlineInputClock,_silence,_heartbeat;
        private Dictionary<string,object> CurrentRaceState=>_onlineMode&&_onlineView!=null?_onlineView:(Dictionary<string,object>)_session.View("black")["state"];
        private bool RaceFinished=>_onlineMode&&_onlineView!=null?(bool)_onlineView["finished"]:_kit.Finished;
        private string RaceWinner=>_onlineMode&&_onlineView!=null?(string)_onlineView["winner"]:_kit.Winner;
        private double RaceTime=>_onlineMode&&_onlineView!=null?Convert.ToDouble(_onlineView["time"]):_kit.Time;
        private void InitializeOnline(Font font)
        {
            _room=new GuestRoomClient("oci",true);_roomHud=new NativeRoomHud(font);
            var host=new GameObject("GameFoundationRoom-"+Guid.NewGuid().ToString("N"));host.transform.SetParent(transform,false);_transport=host.AddComponent<JsonRoomTransport>();
            _room.Outbound=_transport.Send;
            _room.CredentialsChanged=()=>_transport.SaveStored(_room.Code,_room.Token);
            _transport.Stored=d=>_room.Restore(GuestRoomClient.Text(d,"code"),GuestRoomClient.Text(d,"token"));
            _transport.Opened=_room.Opened;
            _transport.Closed=()=>{_room.Closed();if(_onlineMode)_lifecycle.NavigateTo(WebGameScreen.Lobby);ClearQueuedActions();};
            _transport.Message=ReceiveRoom;
            _roomActions=new NativeRoomActions {
                Forget=()=>{_room.ClearRejectedResume();_transport.Stop();_lifecycle.NavigateTo(WebGameScreen.Friends);},
                Back=BackFromOnline,Create=()=>ConnectOnline("create"),Join=()=>ConnectOnline("join"),Reconnect=()=>ConnectOnline("resume"),
                Select=kind=>{_lifecycle.SetSelectedCharacter(kind);_room.Select(kind);},Ready=_room.Ready,Chat=_room.Chat,
                Leave=LeaveOnline,Resume=()=>{if(_room.Connected&&_room.BothConnected)_lifecycle.NavigateTo(WebGameScreen.Playing);}
            };
            _transport.LoadStored();
        }
        private void OpenOnlineFriends()
        {_onlineMode=true;_lifecycle.MarkUserInteracted();ClearQueuedActions();_lifecycle.NavigateTo(_room.HasRoom?WebGameScreen.Lobby:WebGameScreen.Friends);}
        private void ConnectOnline(string operation)
        {
            if(_room.Busy||_room.Leaving)return;
            _onlineMode=true;_silence=0;_hadSnapshot=false;
            _room.Begin(operation,_lifecycle.SelectedCharacter);_lifecycle.NavigateTo(WebGameScreen.Friends);
            _transport.Connect("/race-rooms","https://casualaigame.online/");
        }
        private void LeaveOnline()
        {
            if(!_room.Connected)return;
            _awaitingExit=true;ClearQueuedActions();_room.Leave();
        }
        private void BackFromOnline()
        {
            if(_room.Busy||_room.Leaving)return;
            if(_room.HasRoom&&_room.Connected){LeaveOnline();return;}
            // Preserve disconnected credentials; returning to solo does not claim a server leave.
            _transport.Stop();_onlineMode=false;_roomHud.Visible(false);
            _lifecycle.NavigateTo(WebGameScreen.Title);PrepareRaceSession(_lifecycle.SelectedCharacter,false);
        }
        private void ReceiveRoom(Dictionary<string,object> message)
        {
            long previous=_room.Sequence,heartbeat=_room.Heartbeats;_room.Receive(message);
            if(_room.Heartbeats!=heartbeat)_silence=0;
            if(_room.ResumeRejected){_transport.Stop();_lifecycle.NavigateTo(WebGameScreen.Lobby);ClearQueuedActions();return;}
            if(GuestRoomClient.Text(message,"type")=="left"&&_awaitingExit&&!_room.HasRoom)
            {_awaitingExit=false;_transport.Stop();_onlineMode=false;_lifecycle.NavigateTo(WebGameScreen.Title);PrepareRaceSession(_lifecycle.SelectedCharacter,false);return;}
            if(!_onlineMode||_room.Sequence==previous||_room.Frame==null)return;
            _silence=0;
            _onlineView=ServantsOnlineProjection.Build(_room.Frame,_kit.Config.Seasons);
            var me=(Dictionary<string,object>)((Dictionary<string,object>)_onlineView["racers"])["black"];
            bool reset=_onlineRound!=_room.Round||_onlineSeat!=_room.Seat;
            if(reset)
            {
                _onlineRound=_room.Round;_onlineSeat=_room.Seat;_playerSeq=0;_finishClock=0;_hadSnapshot=false;
                _trackWorld.Rebuild(ServantsOnlineProjection.Boxes(_onlineView),ServantsOnlineProjection.Waters(_onlineView),new List<TrackZoneDef>());
                _pickupHud.Reset();_feedback.Reset("방향키 이동 · Z 능력 · X 아이템");_cameraRig.ResetEffects();ClearQueuedActions();
            }
            _playerSeq=Math.Max(_playerSeq,Convert.ToInt32(me["last_seq"]));
            string actualKind=(string)me["kind"];if(_lifecycle.SelectedCharacter!=actualKind)_lifecycle.SetSelectedCharacter(actualKind);
            string notice=GuestRoomClient.Text(me,"notice");if(notice!="")_feedback.SetBanner(notice);
            string item=GuestRoomClient.Text(me,"item");double opening=Convert.ToDouble(me["opening"]);
            if(_hadSnapshot)
            {
                if(opening>0&&_previousOpening<=0){HandleSessionEvent(new GameEvent("pickup_accepted",new Dictionary<string,object>{{"player_id","black"}}));_pickupHud.BeginOpening((float)opening);}
                if(item!=""&&item!=_previousItem)HandleSessionEvent(new GameEvent("pickup_opened",new Dictionary<string,object>{{"player_id","black"},{"item_id",item}}));
                if(item==""&&_previousItem!="")HandleSessionEvent(new GameEvent("item_consumed",new Dictionary<string,object>{{"player_id","black"}}));
            }
            _previousOpening=opening;_previousItem=item;_hadSnapshot=true;
            if(_room.Phase=="playing"&&_room.BothConnected)
            {
                if(_lifecycle.CurrentScreen==WebGameScreen.Lobby||_lifecycle.CurrentScreen==WebGameScreen.Friends)_lifecycle.NavigateTo(WebGameScreen.Playing);
            }
            else if(_room.Phase!="finished")_lifecycle.NavigateTo(WebGameScreen.Lobby);
        }
        private bool UpdateOnlineMode()
        {
            _room.Tick(Time.unscaledDeltaTime);if(!_onlineMode)return false;
            _silence+=Time.unscaledDeltaTime;
            // Browser suspension is not a socket close. Let the transport report actual
            // disconnects; sync below requests authority state after a quiet interval.
            bool editing=_roomHud.Editing;
            if(!editing&&Input.GetKeyDown(KeyCode.M))ToggleMute();
            if(!editing&&Input.GetKeyDown(KeyCode.Escape))
            {
                if(_lifecycle.CurrentScreen==WebGameScreen.Playing)_lifecycle.NavigateTo(WebGameScreen.Paused);
                else if(_lifecycle.CurrentScreen==WebGameScreen.Paused&&_room.BothConnected)_lifecycle.NavigateTo(WebGameScreen.Playing);
                else if(_lifecycle.CurrentScreen==WebGameScreen.Friends)BackFromOnline();
                ClearQueuedActions();
            }
            _heartbeat+=Time.unscaledDeltaTime;if(_room.Connected&&_room.HasRoom&&_silence>2&&_heartbeat>2){_heartbeat=0;_room.Sync();}
            if(_room.Phase=="finished"&&_onlineView!=null&&_lifecycle.CurrentScreen==WebGameScreen.Playing)
            {_finishClock+=Time.deltaTime;if(_finishClock>=FinishPresentationSeconds)_lifecycle.NavigateTo(WebGameScreen.Lobby);}
            bool driving=_lifecycle.CurrentScreen==WebGameScreen.Playing&&_room.Connected&&_room.BothConnected&&_room.Phase=="playing"&&!editing;
            double forward=0,lateral=0;
            if(driving)
            {
                _pickupHud.Tick(Time.deltaTime);
                if(Input.GetKeyDown(KeyCode.Z)||Input.GetKeyDown(KeyCode.A))_skillQueued=true;
                if(Input.GetKeyDown(KeyCode.X)||Input.GetKeyDown(KeyCode.S))_itemQueued=true;
                var touch=_lifecycle.ShouldShowTouchControls?_touchHud.PollInput():default;
                _skillQueued|=touch.SkillPressed;_itemQueued|=touch.ItemPressed;
                forward=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
                lateral=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
                if(Math.Abs(touch.Forward)>.01)forward=touch.Forward;if(Math.Abs(touch.Lateral)>.01)lateral=touch.Lateral;
            }
            else {_skillQueued=false;_itemQueued=false;_touchHud.ReleaseAll();}
            _onlineInputClock+=Time.unscaledDeltaTime;
            if(_onlineInputClock>=.05f)
            {_onlineInputClock=0;_room.Input(++_playerSeq,forward,lateral,driving&&_skillQueued,driving&&_itemQueued);_skillQueued=_itemQueued=false;}
            _feedback.Tick(Time.deltaTime);
            if(_onlineView!=null&&_lifecycle.CurrentScreen==WebGameScreen.Playing)RenderView();
            return true;
        }
        private bool DrawRoomScreen()
        {
            bool show=_onlineMode&&(_lifecycle.CurrentScreen==WebGameScreen.Friends||_lifecycle.CurrentScreen==WebGameScreen.Lobby||_lifecycle.CurrentScreen==WebGameScreen.Paused);
            _roomHud.Visible(show);if(!show)return false;
            _menuHud.SetVisible(false);_hud.SetVisible(false);_touchHud.SetVisible(false);_pickupHud.Draw(false,Vector2.zero,_lifecycle.ReducedMotion);
            _roomHud.Draw(_room,_lifecycle.SelectedCharacter,_lifecycle.TextScale,_lifecycle.CurrentScreen==WebGameScreen.Paused,_roomActions);return true;
        }
        private void OnlineFocusGained(){_silence=0;_heartbeat=0;if(_onlineMode&&_room.Connected)_room.Sync();}
        private void OnlineFocusLost(){if(_onlineMode)_room.Input(++_playerSeq,0,0,false,false);}
    }
}
#endif
