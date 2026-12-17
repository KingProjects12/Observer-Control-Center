import QtQuick
import QtQuick.Layouts
import QtQuick.Controls.Basic

ColumnLayout {
    id: root
    property string view: "csv"
    property string label: ""
    property var pageData: ({})
    property int offset: 0
    property int column: 0
    property int revision: 0
    property string request: ""
    readonly property var headings: pageData.columns || []
    readonly property var lines: pageData.rows || []
    readonly property string operationState: (core.state.activity || {}).state || ""
    readonly property string source: view === "traffic" ? (core.state.trafficFile || "") : (core.state.source || "")
    readonly property int reportRevision: core.state.reportRevision || 0
    readonly property bool online: core.online
    function refresh() {
        if (!visible || !core.online) return
        request = view + "-" + (++revision) + "-" + Date.now()
        core.command("table.page", {view:view, offset:offset, column:column, query:search.text, request:request})
    }
    function reset() {
        request=""; offset=0; column=0; pageData=({})
        if (visible && online) fetch.restart()
    }
    onVisibleChanged: if (visible) reset()
    onViewChanged: reset()
    onSourceChanged: reset()
    onOnlineChanged: reset()
    onReportRevisionChanged: reset()
    onOperationStateChanged: if (operationState !== "running") reset()
    Timer { id:fetch; interval:90; onTriggered:root.refresh() }
    Connections {
        target:core
        function onTablePage(page) { if (root.visible && root.request === page.request) root.pageData=page }
    }
    RowLayout {
        Layout.fillWidth:true
        Label {text:root.label; color:"#edf3f7";font.pixelSize:17;font.bold:true}
        GlassField {id:search; Layout.fillWidth:true; placeholderText:qsTr("Поиск по таблице");Accessible.name:placeholderText; selectByMouse:true; onTextEdited:root.reset()}
    }
    Flickable {
        id: sheet
        Layout.fillWidth:true; Layout.fillHeight:true; clip:true; boundsBehavior:Flickable.StopAtBounds
        contentWidth:Math.max(width,root.headings.length*145);contentHeight:body.implicitHeight
        ScrollBar.horizontal: ScrollBar {}
        ScrollBar.vertical: ScrollBar {}
        Column {
            id:body;width:sheet.contentWidth
            Repeater {
                model:[root.headings].concat(root.lines)
                Row {
                    id:record; required property int index; required property var modelData
                    Repeater {model:record.modelData
                        Rectangle { required property var modelData; width:Math.max(145,body.width/Math.max(1,root.headings.length));height:33
                            color:record.index===0?"#284656":record.index%2===0?"#182d3d":"#152937"
                            Label {anchors.fill:parent;leftPadding:6;rightPadding:4;text:modelData;textFormat:Text.PlainText;elide:Text.ElideRight;verticalAlignment:Text.AlignVCenter;color:"#edf3f7"
                                ToolTip.visible:cellHover.hovered && truncated; ToolTip.text:text
                                HoverHandler {id:cellHover}
                            }
                        }
                    }
                }
            }
        }
        Label {visible:root.pageData.total===0;anchors.centerIn:parent;text:qsTr("Нет строк для выбранного фильтра");color:"#aac1cd"}
    }
    RowLayout {
        Label {Layout.fillWidth:true;text:root.pageData.total ? (root.offset+1)+"–"+Math.min(root.offset+25,root.pageData.total)+" / "+root.pageData.total : qsTr("0 строк");color:"#c6dce4"}
        GlassButton {text:qsTr("Столбцы ←");visible:root.pageData.columnCount>10;enabled:root.column>0;onClicked:{root.column=Math.max(0,root.column-10);root.refresh()}}
        GlassButton {text:qsTr("Столбцы →");visible:root.pageData.columnCount>10;enabled:root.column+10<root.pageData.columnCount;onClicked:{root.column+=10;root.refresh()}}
        GlassButton {text:qsTr("Назад");enabled:root.offset>0;onClicked:{root.offset-=25;root.refresh()}}
        GlassButton {text:qsTr("Далее");enabled:root.offset+25<(root.pageData.total||0);onClicked:{root.offset+=25;root.refresh()}}
    }
}
