AyakaLauncher 本地 https 证书安装包（本机导出）
====================================================

一、这是什么
------------
本安装包由 AyakaLauncher 在本机导出，内含本机 Ayakaleaf 服务的本地 https 证书
与一键安装 / 卸载脚本。证书由启动器在服务首次启动时为本机生成（每台机器指纹不同），
与启动器自动加入「当前用户 → 受信任的根证书颁发机构」的是同一张。

该证书是仅限 localhost 的终端实体证书（Basic Constraints: CA:FALSE，
Extended Key Usage: serverAuth），只对 localhost / 127.0.0.1 / ::1 生效，
不能为其他域名签发证书，也不会改变浏览器 / IDM 等对其他网站证书的信任判断。

证书指纹（SHA-1）：{{THUMBPRINT}}

本安装包用于以下场景：
  - 清理/重置过证书存储，想手动恢复信任
  - 需要给本机其他 Windows 账户安装（-AllUsers，需要管理员）
  - 浏览器或其他工具提示证书不受信任，需要单独修复
  - 需要用系统证书存储的外部工具（curl / 脚本等）访问本地 https
  - 想把同一张证书装进本机其他浏览器 / 工具（如 Firefox 手动导入）

二、文件说明
------------
  ayaka-ca.crt          本机服务的证书（公钥，不含私钥；也可直接双击走 Windows 导入向导）
  Install-AyakaCA.bat   一键安装 / 卸载入口（双击即可）
  Install-AyakaCA.ps1   实际执行脚本（由 bat 调用）
  README.txt            本说明

三、使用方法
------------
1. 安装到当前用户（推荐，无需管理员）
   解压后双击 Install-AyakaCA.bat，按提示确认即可。

2. 安装到本机所有用户（需要管理员）
   在命令提示符 / PowerShell 中执行：
     Install-AyakaCA.bat -AllUsers
   脚本会自动请求管理员权限（UAC）。

3. 卸载
   Install-AyakaCA.bat -Uninstall                 卸载当前用户的证书
   Install-AyakaCA.bat -Uninstall -AllUsers       卸载本机所有用户的证书

4. 只想手动导入证书
   双击 ayaka-ca.crt → 安装证书 → 选择「本地计算机」或「当前用户」→
   将证书放入以下存储 → 浏览 → 「受信任的根证书颁发机构」→ 完成。

四、说明与注意
--------------
- 证书只签发给本机 localhost / 127.0.0.1 / ::1，只用于本机本地服务，且不是 CA
  （CA:FALSE），无法为其他网站签发证书。
- 本安装包不包含私钥；私钥仅保存在本机服务容器内供 nginx 使用。
- 旧版本启动器曾把 localhost 证书生成为 CA:TRUE 的根 CA（对任意域名有签发能力，
  会全局影响浏览器与 IDM 等其他组件）。新版安装 / 卸载脚本会自动清理这类旧证书；
  启动器启动服务时也会重新生成叶证书并清理旧根 CA，无需手动处理。
- 本证书与启动器自动信任的证书相同；若服务数据被清空 / 重建导致证书重新生成，
  请重新从启动器导出安装包。
- Firefox 默认不读取 Windows 系统证书存储。如需在 Firefox 中信任，可在
  about:config 中把 security.enterprise_roots.enabled 设为 true，或在 Firefox
  「设置 → 隐私与安全 → 证书 → 查看证书 → 证书颁发机构 → 导入」中导入
  ayaka-ca.crt 并勾选「信任由此证书颁发机构来标识网站」。
- 安装脚本只写入当前用户（或经你确认的管理员模式下的本机）的证书存储，不修改
  其他系统设置。
