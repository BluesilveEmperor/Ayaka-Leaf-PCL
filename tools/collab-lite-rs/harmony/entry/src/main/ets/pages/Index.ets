import { webview } from '@kit.ArkWeb';

@Entry
@Component
struct Index {
  @State private address: string = ''
  @State private endpoint: string = ''
  @State private message: string = ''
  private controller: webview.WebviewController = new webview.WebviewController()

  private connect(): void {
    const url = this.address.trim()
    const match = /^http:\/\/127\.0\.0\.1:([1-9][0-9]{0,4})\/#[a-f0-9]{32}$/.exec(url)
    if (!match || Number(match[1]) > 65535) {
      this.message = '请粘贴本机 ayaka ui 输出的完整地址，包含 # 后的临时密钥。'
      return
    }
    this.endpoint = url
    this.address = ''
    this.message = ''
  }

  build() {
    Column() {
      if (this.endpoint.length === 0) {
        Column({ space: 18 }) {
          Text('Ayaka').fontSize(32).fontWeight(FontWeight.Bold).fontColor('#007DBE')
          Text('连接本机协作端').fontSize(22).fontWeight(FontWeight.Medium)
          Text('在本机终端或融合开发引擎运行 ayaka ui，复制临时地址。协作期间请保持进程运行。')
            .fontSize(15).lineHeight(24).fontColor('#42637C')
          TextInput({ text: this.address, placeholder: 'http://127.0.0.1:端口/#临时密钥' })
            .type(InputType.Password).maxLength(96).height(48).backgroundColor(Color.White)
            .onChange((value: string) => { this.address = value })
          if (this.message.length > 0) {
            Text(this.message).fontColor('#B02424').fontSize(14)
          }
          Button('连接').width('100%').height(46).backgroundColor('#007DBE')
            .onClick(() => { this.connect() })
        }.alignItems(HorizontalAlign.Start).width('90%').constraintSize({ maxWidth: 560 })
        .backgroundColor('#F8FCFF').padding(24).borderRadius(16)
      } else {
        Row() {
          Button('断开界面').onClick(() => { this.endpoint = '' })
          Button('返回协作页').onClick(() => { this.controller.loadUrl(this.endpoint) })
        }.justifyContent(FlexAlign.SpaceBetween).width('100%').padding(10)
        Web({ src: this.endpoint, controller: this.controller })
          .javaScriptAccess(true).domStorageAccess(true).fileAccess(false)
          .onLoadIntercept((event) => {
            if (!event || !event.data.isMainFrame()) {
              return false
            }
            return !/^http:\/\/127\.0\.0\.1:[0-9]{1,5}\//.test(event.data.getRequestUrl())
          })
          .width('100%').layoutWeight(1)
      }
    }.width('100%').height('100%').justifyContent(FlexAlign.Center).backgroundColor('#E3F3FF')
  }
}
