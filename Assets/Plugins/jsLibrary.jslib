// Browser saves for DemonicsSaver (WebGL builds): settings are kept in the browser's localStorage.
mergeInto(LibraryManager.library, {
    FunctionImplementedInJavaScriptLibraryFile: function (utf8String) {
        window.alert(UTF8ToString(utf8String));
    },

    LoadData: function (yourkey) {
        var value = null;
        try { value = window.localStorage.getItem(UTF8ToString(yourkey)); } catch (e) { }
        if (value === null) return 0;
        var bufferSize = lengthBytesUTF8(value) + 1;
        var buffer = _malloc(bufferSize);
        stringToUTF8(value, buffer, bufferSize);
        return buffer;
    },

    SaveData: function (yourkey, yourdata) {
        try { window.localStorage.setItem(UTF8ToString(yourkey), UTF8ToString(yourdata)); } catch (e) { }
    }
});
