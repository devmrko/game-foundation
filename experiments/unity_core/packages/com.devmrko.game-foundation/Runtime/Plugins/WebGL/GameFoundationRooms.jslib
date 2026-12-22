mergeInto(LibraryManager.library, {
  $GFRoomSockets: {},
  GFRoomConnect__deps: ['$GFRoomSockets'],
  GFRoomConnect: function(namePointer,pathPointer) {
    var name=UTF8ToString(namePointer),path=UTF8ToString(pathPointer);
    if(path!=="/race-rooms"&&path!=="/derby-rooms")return;
    var old=GFRoomSockets[name];if(old){delete GFRoomSockets[name];old.close();}
    var socket=new WebSocket((location.protocol==="https:"?"wss://":"ws://")+location.host+path);
    GFRoomSockets[name]=socket;
    socket.onopen=function(){if(GFRoomSockets[name]===socket)SendMessage(name,"ReceiveRoomOpen","");};
    socket.onmessage=function(event){if(GFRoomSockets[name]===socket&&typeof event.data==="string"&&event.data.length<=262144)SendMessage(name,"ReceiveRoomText",event.data);};
    socket.onclose=function(){if(GFRoomSockets[name]===socket){delete GFRoomSockets[name];SendMessage(name,"ReceiveRoomClosed","");}};
    socket.onerror=function(){if(GFRoomSockets[name]===socket)socket.close();};
  },
  GFRoomSend__deps: ['$GFRoomSockets'],
  GFRoomSend: function(namePointer,valuePointer) {
    var socket=GFRoomSockets[UTF8ToString(namePointer)];
    if(socket&&socket.readyState===WebSocket.OPEN&&socket.bufferedAmount<65536)socket.send(UTF8ToString(valuePointer));
  },
  GFRoomClose__deps: ['$GFRoomSockets'],
  GFRoomClose: function(namePointer) {var name=UTF8ToString(namePointer),socket=GFRoomSockets[name];delete GFRoomSockets[name];if(socket)socket.close();},
  GFRoomStore: function(valuePointer) {try {var value=UTF8ToString(valuePointer),d=JSON.parse(value);if(d.code&&d.token)sessionStorage.setItem('gf-unity-servants-room',value);else sessionStorage.removeItem('gf-unity-servants-room');}catch(e){}},
  GFRoomOnlineStart: function() {return new URLSearchParams(window.location.search).get("mode")==="friends"?1:0;},
  GFRoomRead: function(namePointer) {var value='{}';try {value=sessionStorage.getItem('gf-unity-servants-room')||'{}';}catch(e){}SendMessage(UTF8ToString(namePointer),'ReceiveRoomStored',value);}
});
