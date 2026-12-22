mergeInto(LibraryManager.library, { GFUiPixelRatio: function() { var c=Module.canvas; return c && c.clientWidth && c.width ? c.width/c.clientWidth : (window.devicePixelRatio || 1); },
  GFUiOpenSitePath: function(pointer) {
    var path=UTF8ToString(pointer);
    if(path.charAt(0)!=="/" || path.indexOf("//")===0 || path.indexOf("\\")!==-1) return;
    window.location.assign(new URL(path,window.location.origin).href);
  }
});
