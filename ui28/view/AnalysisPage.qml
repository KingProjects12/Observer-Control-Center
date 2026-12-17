import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts
import QtQuick.Dialogs

ColumnLayout {
    id: root;spacing:6
    property var first:[]
    property var second:[]
    property bool choosingLater:false
    readonly property var summary:core.state.analysis || ({})
    readonly property var op:core.state.activity || ({})
    readonly property bool ready:core.online && op.state!=="running"
    Flow {
        Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
        Button {text:"Выбрать CSV…";enabled:root.ready;onClicked:{root.choosingLater=false;files.open()}}
        Button {text:"Поздний период…";enabled:root.ready;onClicked:{root.choosingLater=true;files.open()}}
        Button {text:"Анализировать";enabled:root.ready && (root.first.length || !!core.state.source)
            onClicked:core.command("analysis.run",{files:root.first.length ? root.first : [core.state.source]})}
        Button {text:"Сравнить";enabled:root.ready && root.first.length>0 && root.second.length>0
            onClicked:core.command("analysis.compare",{files:root.first,later:root.second})}
        Button {text:"Проверить наблюдавшиеся TCP";enabled:root.ready && !!root.summary.canCheckTcp;onClicked:tcp.open()}
    }
    Label {Layout.fillWidth:true;text:"Ранний период: "+(first.length?first.map(p=>p.split(/[\\/]/).pop()).join(", "):(core.state.source || "не выбран"))+
        (second.length?"  ·  Поздний: "+second.map(p=>p.split(/[\\/]/).pop()).join(", "):"");elide:Text.ElideMiddle}
    RowLayout {
        ComboBox{id:mode;model:["Назначения","Источники","Изменения","Изменения источников","Проверка файлов","Только TCP"]}
        Label {Layout.fillWidth:true;text:root.summary.destinations!==undefined ? "Назначений: "+root.summary.destinations+" · Источников: "+root.summary.sources : "Анализ ещё не выполнен";elide:Text.ElideRight}
    }
    ReportTable {Layout.fillWidth:true;Layout.fillHeight:true;view:["endpoints","sources","changes","sourceChanges","audit","tcp"][mode.currentIndex]}
    FileDialog {
        id:files; fileMode:FileDialog.OpenFiles;nameFilters:["CSV (*.csv)"]
        onAccepted:{
            let names=Array.from(selectedFiles, url=>core.filePath(url))
            if(root.choosingLater)root.second=names
            else root.first=names
        }
    }
    Dialog {
        id:tcp; modal:true;anchors.centerIn:Overlay.overlay;title:"Проверить наблюдавшиеся назначения?"
        standardButtons:Dialog.Yes | Dialog.No;onAccepted:core.command("analysis.tcp",{confirmed:true})
        Label {text:"Проверяются только наблюдавшиеся TCP-порты в выбранной частной сети.";wrapMode:Text.Wrap}
    }
}
