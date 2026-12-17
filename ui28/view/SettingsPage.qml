import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ScrollView {
    id: page
    required property string mode
    required property var main
    readonly property var preferences: core.state.settings || ({})
    readonly property var themes: core.state.themes || []
    readonly property var chosen: themes[presets.currentIndex] || ({})
    clip:true
    contentWidth:availableWidth
    function reset() {
        presets.currentIndex=Math.max(0,themes.findIndex(t=>t.id===preferences.theme))
        languages.currentIndex=preferences.language==="en"?1:0
        snow.checked=preferences.snow!==false
    }
    onVisibleChanged:if(visible)reset()
    Component.onCompleted:reset()
    ColumnLayout {
        width:page.availableWidth
        spacing:12
        ColumnLayout {
            visible:page.mode==="appearance"
            Layout.fillWidth:true
            spacing:13
            Label {text:qsTr("Внешний вид");font.pixelSize:20;font.bold:true}
            RowLayout {
                Label {text:qsTr("Тема")}
                GlassChoice {id:presets; model:page.themes; textRole:"name";Layout.preferredWidth:260;Accessible.name:qsTr("Тема оформления")}
            }
            Rectangle {
                color:page.chosen.bg||"#152533";radius:14
                Layout.preferredHeight:75
                Layout.fillWidth:true
                Rectangle {
                    anchors.fill:parent
                    anchors.margins:12
                    radius:10
                    color:page.chosen.panel||"#1d3540"
                    border.color:page.chosen.stroke||"#405873"
                    Label {anchors.centerIn:parent;color:page.chosen.accent||"#9cead7";text:page.chosen.name||"";font.bold:true}
                }
            }
            RowLayout {
                Label {text:qsTr("Стекло")}
                GlassChoice {
                    Accessible.name:qsTr("Прозрачность панелей")
                    model:[qsTr("Полупрозрачное"),qsTr("Максимум"),qsTr("Матовое")]
                    currentIndex:page.main.glassMode
                    onActivated:i=>page.main.glassMode=i
                }
            }
            CheckBox {id:snow;visible:!!page.chosen.snow;text:qsTr("Снег в зимней теме")}
            RowLayout {
                Label {text:qsTr("Язык")}
                GlassChoice {id:languages;model:["Русский","English"];Accessible.name:qsTr("Язык интерфейса")}
            }
            RowLayout {
                GlassButton {text:qsTr("Применить");enabled:core.online&&!page.main.busy && !!page.chosen.id
                    onClicked:core.command("settings.save",{theme:page.chosen.id,language:languages.currentIndex===1?"en":"ru",snow:snow.checked})}
                GlassButton {text:qsTr("Вернуть сохранённые");onClicked:page.reset()}
            }
            GlassButton {text:qsTr("Виджеты рабочего стола");onClicked:page.main.navigate(8)}
        }
        ColumnLayout {
            visible:page.mode==="updates"
            Layout.fillWidth:true
            spacing:12
            Label {text:"Observer "+(core.state.version||"2.8");font.pixelSize:22;font.bold:true}
            Label {Layout.fillWidth:true;wrapMode:Text.Wrap;text:qsTr("Тестовая сборка. Проверка вручную доступна для официальных выпусков. Установка обновлений отключена.")}
            Label {Layout.fillWidth:true;wrapMode:Text.Wrap;text:core.state.updateStatus||"";color:"#a1ebce"}
            RowLayout {
                GlassButton {text:qsTr("Проверить обновления");enabled:core.online&&!page.main.busy;onClicked:core.command("updates.check",{})}
                GlassButton {text:qsTr("Открыть GitHub Releases");onClicked:Qt.openUrlExternally("https://github.com/KingProjects12/Observer-Control-Center/releases")}
            }
            Label {Layout.fillWidth:true;wrapMode:Text.Wrap;text:core.state.releaseNotes||"";textFormat:Text.PlainText}
        }
        ColumnLayout {
            visible:page.mode==="guide"
            Layout.fillWidth:true
            spacing:10
            Repeater {
                model:[
                    {section:4,text:qsTr("Вставьте адреса управляемых роутеров. Для TOP трафика и проверки TCP выберите один адрес. VPN использует существующий маршрут.")},
                    {section:2,text:qsTr("Задайте IPv4-сети в формате CIDR через запятую. У сбора NAT и анализа CSV отдельные фильтры. Пустое поле оставляет все назначения.")},
                    {section:5,text:qsTr("Загрузите файл в разделе «Отчёты». Поиск по таблице найдёт адрес, порт, имя или протокол.")},
                    {section:6,text:qsTr("Выберите CSV первого периода и более поздние файлы для сравнения. Проверка TCP доступна для наблюдавшихся назначений в одной частной сети /24–/32.")},
                    {section:1,text:qsTr("Сохраните копию исходного CSV или выгрузите результаты анализа вместе с книгой Excel. «Показать в папке» выделяет сохранённый результат.")},
                    {section:8,text:qsTr("Откройте редактор, выберите размер и добавьте карточку. После сохранения тяните её прямо на рабочем столе. Esc отменяет перенос. Правая кнопка открывает параметры.")}
                ]
                RowLayout {
                    required property var modelData
                    Layout.fillWidth:true
                    GlassButton {text:page.main.pages[modelData.section]; Layout.preferredWidth:204; onClicked:page.main.navigate(modelData.section)}
                    Label {text:modelData.text; Layout.fillWidth:true; wrapMode:Text.Wrap; color:"#c8dce2"}
                }
            }
        }
    }
}
