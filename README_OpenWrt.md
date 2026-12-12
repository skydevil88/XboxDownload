# 相关项目
- **[kamingchan/XboxDownloadOpenWrt](https://github.com/kamingchan/XboxDownloadOpenWrt)**：OpenWrt 路由器 Xbox 下载加速插件
- **[VictorTran1023/openwrt-xbox-fullspeed-kit](https://github.com/VictorTran1023/openwrt-xbox-fullspeed-kit)**：OpenWrt 透明代理环境下的 Xbox 满速下载与分流套件
- **[Zachery-Liu/luci-app-xboxdownload-openwrt](https://github.com/Zachery-Liu/luci-app-xboxdownload-openwrt)**：OpenWrt 的 Xbox 下载加速 LuCI 插件


# OpenWrt 安装 Lighttpd、Nginx、Caddy，使用URL重写跳转国内CDN服务器加速下载
提速原理请参考PC [Xbox下载助手](https://github.com/skydevil88/XboxDownload "Xbox下载助手")，同时支持PC微软商店加速。
支持Docker路由器(小米、TP-LINK等部分型号)、NAS也可以通过Docker使用macvlan创建独立ip安装Nginx实现跳转国内下载。

Xbox使用此方法需要关闭路由器IPv6功能，如果有其它设备需要用到IPv6，可以在 网络->防火墙->自定义规则 中添加以下规则屏蔽掉Xbox的IPv6。（AA:BB:CC:DD:EE:FF 替换成 Xbox Mac 地址）

```bash
ip6tables -I INPUT -p udp -m mac --mac-source AA:BB:CC:DD:EE:FF --dport 547 -j DROP
ip6tables -I INPUT -p icmpv6 -m mac --mac-source AA:BB:CC:DD:EE:FF -j DROP
```

以下教程里面的 192.168.1.1 替换为您的Openwrt路由器的ip地址

# 2026-11-11 更新 SRV转发
```bash
增加以下四个重定向域名
5.xb.delivery.microsoft.com		# 谷歌云
assets1.xboxlive.com.edgesuite.net	# Akamai
cl-glcb907925.gcdn.co			# G-Core
fg.microsoft.map.fastly.net		# Fastly
```
或者参考 https://github.com/skydevil88/XboxDownload/issues/156#issuecomment-6764990867 通过Dnsmasq（DHCP/DNS）做SRV转发，目标直接填写 assets2.xboxlive.cn

另外把 assets1、assets2 拆分，避免 assets1 域名抽风时全部不能连接。

## 方法一：Lighttpd 
B站视频教程：https://www.bilibili.com/video/BV1wP4y1G7zf

1. 修改uhttpd端口（修改后进入OpenWrt管理页面要用 192.168.1.1:8080，修改端口目的是要让出80端口给Lighttpd或者Nginx使用）
```bash
vi /etc/config/uhttpd
#按 i 进入编辑模式，把监听端口 80 改为 8080
list listen_http '0.0.0.0:80' --> list listen_http '0.0.0.0:8080
list listen_http '[::]:80' --> list listen_http '[::]:8080'
#按ESC键 跳到命令模式，然后输入 :wq 保存文件并退出vi, 重启uhttpd
/etc/init.d/uhttpd restart
```
![图1](images/OpenWrt/Op1.png)

2.安装 lighttpd
```bash
opkg update
opkg install lighttpd lighttpd-mod-redirect lighttpd-mod-proxy
```

3.配置 lighttpd
```bash
vi /etc/lighttpd/lighttpd.conf
```

按 i 进入编辑模式，然后复制下面代码，Shift+Inset 粘贴，按ESC键 跳到命令模式，然后输入 :wq 保存文件并退出vi
```bash
# 1. 统一加载需要的模块
server.modules += (
    "mod_redirect",
    "mod_proxy"
)

# 2. 核心下载域名重定向到 assets
$HTTP["host"] =~ "^(assets1|d1|xvcf1)\.xboxlive\.com$" {
    url.redirect = ( "(.*)" => "http://assets1.xboxlive.cn$1" )
}

$HTTP["host"] =~ "^(assets2|d2|xvcf2)\.xboxlive\.com$" {
    url.redirect = ( "(.*)" => "http://assets2.xboxlive.cn$1" )
}

# 3. dlassets 系列域名重定向到 dlassets
$HTTP["host"] == "dlassets.xboxlive.com" {
    url.redirect = ( "(.*)" => "http://dlassets.xboxlive.cn$1" )
}

$HTTP["host"] == "dlassets2.xboxlive.com" {
    url.redirect = ( "(.*)" => "http://dlassets2.xboxlive.cn$1" )
}

# 4. 其他相关微软 CDN / SRV 转发域名重定向到 assets2
$HTTP["host"] =~ "^(5\.xb\.delivery\.microsoft\.com|assets1\.xboxlive\.com\.edgesuite\.net|cl-glcb907925\.gcdn\.co|fg\.microsoft\.map\.fastly\.net)$" {
    url.redirect = ( "(.*)" => "http://assets2.xboxlive.cn$1" )
}

# 5. 兜底转发：其他所有访问统一转发到本地 8080 端口（管理页面或代理后端）
proxy.server = (
    "" => (
        (
            "host" => "127.0.0.1",
            "port" => 8080
        )
    )
)
```

![图2](images/OpenWrt/Op2.png)

启动lighttpd服务以及设置其开机自启
```bash
/etc/init.d/lighttpd start
/etc/init.d/lighttpd enable
#重启lighttpd
/etc/init.d/lighttpd restart
```

4.打开OpenWrt管理页 网络-》主机名 ，添加 主机名：
```bash
xvcf1.xboxlive.com			192.168.1.1
xvcf2.xboxlive.com			192.168.1.1
assets1.xboxlive.com			192.168.1.1
assets2.xboxlive.com			192.168.1.1
d1.xboxlive.com				192.168.1.1
d2.xboxlive.com				192.168.1.1
dlassets.xboxlive.com			192.168.1.1
dlassets2.xboxlive.com			192.168.1.1
#2026-11-11 更新 SRV转发
5.xb.delivery.microsoft.com		192.168.1.1
assets1.xboxlive.com.edgesuite.net	192.168.1.1
cl-glcb907925.gcdn.co			192.168.1.1
fg.microsoft.map.fastly.net		192.168.1.1

#xxx.xxx.xxx.xxx 可以使用Xbox下载助手测速找出最快IP，分三组IP，目前国内IP大部分不通用，需要分别测速(Akamai IP可以通用)
#第一组，主下载域名（PC主机共用）
assets1.xboxlive.cn			xxx.xxx.xxx.xxx
assets2.xboxlive.cn			xxx.xxx.xxx.xxx
d1.xboxlive.cn				xxx.xxx.xxx.xxx
d2.xboxlive.cn				xxx.xxx.xxx.xxx

#第二组，XboxOne部分老游戏下载域名，PC、主机新游戏都不再使用此域名。
dlassets.xboxlive.cn			xxx.xxx.xxx.xxx
dlassets2.xboxlive.cn			xxx.xxx.xxx.xxx

#第三组，应用和部分PC游戏使用此域名下载
dl.delivery.mp.microsoft.com		xxx.xxx.xxx.xxx
tlu.dl.delivery.mp.microsoft.com	xxx.xxx.xxx.xxx
```

![图2](images/OpenWrt/Op3.png)
![图3](images/SpeedTest.png)


最后在浏览器中输入(电脑需要关闭IPv6，建议在 InPrivate 窗口中打开链接，避免浏览器缓存) http://xvcf1.xboxlive.com/Z/routing/extraextralarge.txt, 看到地址变成 http://assets1.xboxlive.cn/Z/routing/extraextralarge.txt 表示成功跳转到cn，接着打开你的Xbox又能愉快地下载。





## 方法二：Nginx	
注：部分使用了Nginx替换Uhttpd固件可以省略步骤 1、2 
1. 修改uhttpd端口, 这次用管理页面直接修改(系统->Web管理)，端口改为8080保存重启。
没有此页面可以参考上面Lighttpd修改uhttpd端口
![图2.1](images/OpenWrt/Op2.1.png)

2. 重启后选择 系统->软件包，刷新列表，过滤器中输入 nginx 查找，找到后安装 nginx。
![图2.2](images/OpenWrt/Op2.2.png)
![图2.3](images/OpenWrt/Op2.3.png)

3. SSH连进路由器
```bash
vi /etc/nginx/conf.d/xbox.conf
```
按 i 进入编辑模式，然后复制下面代码，Shift+Inset 粘贴，按ESC键 跳到命令模式，然后输入 :wq 保存文件并退出vi
```bash
server_names_hash_bucket_size 64;

server {
    listen 80;
    server_name
        assets1.xboxlive.com
        d1.xboxlive.com
        xvcf1.xboxlive.com;

    return 302 http://assets1.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        assets2.xboxlive.com
        d2.xboxlive.com
        xvcf2.xboxlive.com;

    return 302 http://assets2.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name dlassets.xboxlive.com;

    return 302 http://dlassets.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name dlassets2.xboxlive.com;

    return 302 http://dlassets2.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        5.xb.delivery.microsoft.com
        assets1.xboxlive.com.edgesuite.net
        cl-glcb907925.gcdn.co
        fg.microsoft.map.fastly.net;

    return 302 http://assets2.xboxlive.cn$request_uri;
}
```
![图2.4](images/OpenWrt/Op2.4.png)

启动 nginx 服务以及设置其开机自启。
```bash
/etc/init.d/nginx start
/etc/init.d/nginx enable
#重启nginx
/etc/init.d/nginx restart
```
![图2.5](images/OpenWrt/Op2.5.png)

4.打开OpenWrt管理页(http://192.168.1.1:8080) 网络-》主机名 ，添加 主机名：
```bash
xvcf1.xboxlive.com			192.168.1.1
xvcf2.xboxlive.com			192.168.1.1
assets1.xboxlive.com			192.168.1.1
assets2.xboxlive.com			192.168.1.1
d1.xboxlive.com				192.168.1.1
d2.xboxlive.com				192.168.1.1
dlassets.xboxlive.com			192.168.1.1
dlassets2.xboxlive.com			192.168.1.1
#2026-11-11 更新 SRV转发
5.xb.delivery.microsoft.com		192.168.1.1
assets1.xboxlive.com.edgesuite.net	192.168.1.1
cl-glcb907925.gcdn.co			192.168.1.1
fg.microsoft.map.fastly.net		192.168.1.1

#xxx.xxx.xxx.xxx 可以使用Xbox下载助手测速找出最快IP，分 三组IP，目前国内IP大部分不通用，需要分别测速(Akamai IP可以通用)
#第一组，主下载域名（PC主机共用）
assets1.xboxlive.cn			xxx.xxx.xxx.xxx
assets2.xboxlive.cn			xxx.xxx.xxx.xxx
d1.xboxlive.cn				xxx.xxx.xxx.xxx
d2.xboxlive.cn				xxx.xxx.xxx.xxx

#第二组，XboxOne部分老游戏下载域名，PC、主机新游戏都不再使用此域名。
dlassets.xboxlive.cn			xxx.xxx.xxx.xxx
dlassets2.xboxlive.cn			xxx.xxx.xxx.xxx

#第二组，应用和部分PC游戏使用此域名下载
dl.delivery.mp.microsoft.com		xxx.xxx.xxx.xxx
tlu.dl.delivery.mp.microsoft.com	xxx.xxx.xxx.xxx
```

![图2](images/OpenWrt/Op3.png)
![图3](images/SpeedTest.png)


最后在浏览器中输入(电脑需要关闭IPv6，建议在 InPrivate 窗口中打开链接，避免浏览器缓存) http://xvcf1.xboxlive.com/Z/routing/extraextralarge.txt, 看到地址变成 http://assets1.xboxlive.cn/Z/routing/extraextralarge.txt 表示成功跳转到cn，接着打开你的Xbox又能愉快地下载。

## 方法三：Caddy

Caddyfile:

```
http://assets1.xboxlive.com, http://d1.xboxlive.com, http://xvcf1.xboxlive.com {
        redir http://assets1.xboxlive.cn{uri}
}
http://assets2.xboxlive.com, http://d2.xboxlive.com, http://xvcf2.xboxlive.com {
        redir http://assets2.xboxlive.cn{uri}
}
http://dlassets.xboxlive.com {
        redir http://dlassets.xboxlive.cn{uri}
}
http://dlassets2.xboxlive.com {
        redir http://dlassets2.xboxlive.cn{uri}
}
http://5.xb.delivery.microsoft.com, http://assets1.xboxlive.com.edgesuite.net, http://cl-glcb907925.gcdn.co, http://fg.microsoft.map.fastly.net {
        redir http://assets2.xboxlive.cn{uri}
}
```

与方法一、二相同，在路由器中把 *.xboxlive.com 域名劫持到 Caddy 服务器 IP.

## 其它：IIS	
https://tieba.baidu.com/p/7151558145


