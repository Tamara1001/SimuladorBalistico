mergeInto(LibraryManager.library, {
  DownloadTextFile: function (fileNamePtr, contentPtr) {
    var fileName = UTF8ToString(fileNamePtr);
    // El BOM hace que Excel muestre bien las tildes.
    var blob = new Blob(["\uFEFF" + UTF8ToString(contentPtr)], { type: "text/csv;charset=utf-8" });
    var url = URL.createObjectURL(blob);
    var link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }
});
