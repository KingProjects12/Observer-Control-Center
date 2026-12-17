import QtQuick
import QtQuick.Layouts
import QtQuick.Controls.Basic

RowLayout {
    id:strip
    required property var items
    property color accent:"#9fe7d2"
    spacing:9
    Repeater {
        model:strip.items.filter(item=>item.visible!==false)
        Rectangle {
            required property var modelData
            Layout.fillWidth:true
            Layout.preferredWidth:180
            Layout.preferredHeight:66
            radius:12
            color:"#45102232"
            border.color:"#484a7487"
            Label {
                x:13;y:9
                width:parent.width-26
                text:parent.modelData.label
                textFormat:Text.PlainText
                elide:Text.ElideRight
                font.pixelSize:12
                color:"#bad3df"
            }
            Label {
                x:13;y:28
                width:parent.width-26
                text:parent.modelData.value===undefined || parent.modelData.value===null ? "—":String(parent.modelData.value)
                textFormat:Text.PlainText
                elide:Text.ElideRight
                font.pixelSize:22
                font.weight:Font.DemiBold
                color:parent.modelData.warning?"#fec28b":strip.accent
            }
        }
    }
}
