import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts
import QtQuick.Dialogs

ColumnLayout {
    id: root;spacing:6
    signal editFilters()
    signal exportAnalysis()
    readonly property string currentSource:core.state.source||""
    onCurrentSourceChanged:{
        if (first.length && first[0]!==currentSource) {first=[];second=[]}
    }
    property var first:[]
    property var second:[]
    property bool choosingLater:false
    readonly property var summary:core.state.analysis || ({})
    readonly property var op:core.state.activity || ({})
    readonly property bool ready:core.online && op.state!=="running"
    RowLayout {
        Layout.fillWidth:true
        Label {
            Layout.fillWidth:true;elide:Text.ElideRight;textFormat:Text.PlainText
            text:qsTr("Анализ CSV")+" · "+(core.state.filter||qsTr("Все назначения"))
        }
        GlassButton {text:qsTr("Изменить фильтры");onClicked:root.editFilters()}
        GlassButton {text:qsTr("Экспорт CSV и XLSX");enabled:root.ready && !!core.state.analysis;onClicked:root.exportAnalysis()}
    }
    Flow {
        Layout.fillWidth:true;Layout.preferredHeight:childrenRect.height;spacing:6
        GlassButton {text:qsTr("Выбрать CSV…");enabled:root.ready;onClicked:{root.choosingLater=false;files.open()}}
        GlassButton {text:qsTr("Поздний период…");enabled:root.ready;onClicked:{root.choosingLater=true;files.open()}}
        GlassButton {text:qsTr("Анализировать");enabled:root.ready && (root.first.length || !!core.state.source)
            onClicked:core.command("analysis.run",{files:root.first.length ? root.first : [core.state.source]})}
        GlassButton {text:qsTr("Сравнить");enabled:root.ready && root.first.length>0 && root.second.length>0
            onClicked:core.command("analysis.compare",{files:root.first,later:root.second})}
        GlassButton {text:qsTr("Проверить наблюдавшиеся TCP");enabled:root.ready && !!root.summary.canCheckTcp;onClicked:tcp.open()}
    }
    Label {Layout.fillWidth:true;text:qsTr("Ранний период: ")+(first.length?first.map(p=>p.split(/[\\/]/).pop()).join(", "):(core.state.source || qsTr("не выбран")))+
        (second.length?qsTr("  ·  Поздний: ")+second.map(p=>p.split(/[\\/]/).pop()).join(", "):"");elide:Text.ElideMiddle}
    RowLayout {
        GlassChoice {id:mode;model:[qsTr("Назначения"),qsTr("Источники"),qsTr("Изменения"),qsTr("Изменения источников"),qsTr("Проверка файлов"),qsTr("Только TCP")]}
        Label {Layout.fillWidth:true;text:root.summary.destinations!==undefined ? qsTr("Назначений: ")+root.summary.destinations+qsTr(" · Источников: ")+root.summary.sources : qsTr("Анализ ещё не выполнен");elide:Text.ElideRight}
    }
    Label {visible:!!core.state.analysis;Layout.fillWidth:true;elide:Text.ElideRight;color:"#b9dbe2"
        text:qsTr("TCP открыты: ")+(root.summary.openTcp||0)+"   ·   UDP: "+(root.summary.udp||0)+"   ·   "+qsTr("Файлов: ")+(root.summary.files||0)}
    ReportTable {Layout.fillWidth:true;Layout.fillHeight:true;view:["endpoints","sources","changes","sourceChanges","audit","tcp"][mode.currentIndex]}
    FileDialog {
        id:files; fileMode:FileDialog.OpenFiles;nameFilters:["CSV (*.csv)"]
        onAccepted:{
            let names=Array.from(selectedFiles, url=>core.filePath(url))
            if(!names.length) return
            core.command("analysis.clear",{})
            if(root.choosingLater)root.second=names
            else root.first=names
        }
    }
    Dialog {
        id:tcp; modal:true;anchors.centerIn:Overlay.overlay;title:qsTr("Проверить наблюдавшиеся назначения?")
        implicitWidth:Math.min(root.width,456)
        standardButtons:Dialog.Yes | Dialog.No;onAccepted:core.command("analysis.tcp",{confirmed:true})
        Label {text:qsTr("Проверяются только наблюдавшиеся TCP-порты в выбранной частной сети.");wrapMode:Text.Wrap}
    }
}
