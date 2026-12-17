import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ColumnLayout {
    id:root
    required property var main
    property bool chart:false
    readonly property var readings:core.state || ({})
    readonly property var bars:readings.trafficBars || []
    signal selectFile()
    signal saveFile()
    RowLayout {
        Layout.fillWidth:true
        GlassButton {text:qsTr("Выбрать TOP CSV");enabled:core.online&&!root.main.busy;onClicked:root.selectFile()}
        GlassButton {text:qsTr("Собрать трафик");onClicked:root.main.navigate(4)}
        GlassButton {text:qsTr("Сохранить CSV");enabled:core.online&&!root.main.busy&&!!root.readings.trafficFile;onClicked:root.saveFile()}
        Item {Layout.fillWidth:true}
        GlassButton {text:root.chart?qsTr("Таблица"):qsTr("Диаграмма");enabled:!!root.bars.length;onClicked:root.chart=!root.chart}
    }
    MetricStrip {
        visible:!!root.readings.trafficFile
        Layout.fillWidth:true
        accent:root.main.theme.accent||"#9fe7d2"
        items:[{label:qsTr("Устройства"),value:root.readings.deviceCount},{label:qsTr("Активные"),value:root.readings.activeDevices},
            {label:qsTr("Объём"),value:root.readings.trafficTotal},{label:qsTr("Период"),value:root.readings.trafficWindow||"—"}]
    }
    ReportTable {visible:!root.chart; Layout.fillWidth:true;Layout.fillHeight:true;view:"traffic";label:qsTr("Трафик")}
    ListView {
        Layout.fillWidth:true
        Layout.fillHeight:true
        visible:root.chart
        clip:true
        model:root.bars
        delegate:RowLayout {
            required property var modelData
            width:ListView.view.width
            height:43
            Label {Layout.preferredWidth:Math.min(190,parent.width*.32);text:modelData.name;textFormat:Text.PlainText;elide:Text.ElideRight;color:"#e9f4f9"}
            Rectangle {
                Layout.fillWidth:true
                height:10
                radius:5
                color:"#502b4757"
                Rectangle {height:parent.height;radius:5;width:parent.width*modelData.fraction;color:root.main.theme.accent||"#93d7cc"}
            }
            Label {Layout.preferredWidth:100;text:modelData.value;textFormat:Text.PlainText;elide:Text.ElideRight;horizontalAlignment:Text.AlignRight;color:"#c2e9dd"}
        }
        ScrollBar.vertical:ScrollBar {}
    }
    Label {
        Layout.fillWidth:true
        wrapMode:Text.Wrap
        text:qsTr("Показан объём за период. Локальный и VPN-трафик могут учитываться частично.")
        color:"#b3cbd6"
        font.pixelSize:12
    }
}
