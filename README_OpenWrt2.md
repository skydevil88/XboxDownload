### 旧教程备份，请使用 [README_OpenWrt.md](https://github.com/skydevil88/XboxDownload/blob/master/README_OpenWrt.md)


# OpenWrt 安装 Lighttpd、Nginx，使用 URL 重写跳转国内 CDN 服务器加速下载
提速原理请参考 PC [Xbox下载助手](https://github.com/skydevil88/XboxDownload "Xbox下载助手")，同时支持PC微软商店加速。
支持 Docker 路由器(小米、TP-LINK 等部分型号)、NAS 也可以通过 Docker 使用 macvlan 创建独立 ip 安装 Nginx 实现跳转国内下载。

以下教程里面的 `192.168.1.1` 替换为您的 OpenWrt 路由器的 ip 地址

# 前期准备
**1. Xbox 使用此方法时，需要关闭路由器的 IPv6 功能，以防 Xbox 优先使用外部 IPv6 DNS，绕过本地 IPv4 DNS 设置。**
如果有其它设备需要用到 IPv6，也可以通过以下规则设置，仅屏蔽 Xbox 的 IPv6。

<details>
<summary>nftables 规则（OpenWrt 22.03 及更新版本）</summary>

```sh
# 创建规则目录
mkdir -p /usr/share/nftables.d/chain-pre/input

# 写入 IPv6 拦截规则
# 多台 Xbox：每台设备添加一行规则，并将 MAC 地址替换为对应设备的实际 MAC 地址
cat > /usr/share/nftables.d/chain-pre/input/30-block-xbox-icmpv6.nft <<'EOF'
ether saddr AA:BB:CC:DD:EE:FF meta l4proto ipv6-icmp drop
EOF

# 重启防火墙使规则生效
/etc/init.d/firewall restart
```
</details>

<details>
<summary>ip6tables 规则（OpenWrt 21.02 及更早版本）</summary>

在 LuCI 中进入「网络 → 防火墙 → 自定义规则」，添加以下规则

```sh
# 多台 Xbox：每台设备添加一行规则，并将 MAC 地址替换为对应设备的实际 MAC 地址
ip6tables -I INPUT -p icmpv6 -m mac --mac-source AA:BB:CC:DD:EE:FF -j DROP
```
</details>

![Disable IPv6](images/OpenWrt/ipv6.png)

**2. 禁止 Xbox 使用 DNS SRV 获取备用 CDN 绕过规则。**(可选，后面有兜底跳转国内 CDN)

Xbox 下载过程中会额外查询 assets-srvs-net.trafficmanager.net ，通过 DNS SRV 记录获取备用 CDN 导致加速规则失效。

在 LuCI 中进入「网络 → DNS → DNS 记录 → SRV」，SRV 域名填入 `assets-srvs-net.trafficmanager.net`， 目标 `assets2.xboxlive.cn`，端口 `80` https://github.com/skydevil88/XboxDownload/issues/156#issuecomment-6764990867

<details>
<summary>检查效果</summary>

```sh
# PowerShell (Windows)
Resolve-DnsName -Name "assets-srvs-net.trafficmanager.net" -Type SRV

# Bash (Linux/macOS)
dig SRV assets-srvs-net.trafficmanager.net
```

</details>

![DNS SRV](images/OpenWrt/srv.png)


**3. 添加下载域名映射。**

在 LuCI 中进入「网络 → DNS → DNS 记录 → 主机名映射」
```
# 需要跳转国内 CDN 下载域名
assets1.xboxlive.com			192.168.1.1
assets2.xboxlive.com			192.168.1.1
d1.xboxlive.com				192.168.1.1
d2.xboxlive.com				192.168.1.1
xvcf1.xboxlive.com			192.168.1.1
xvcf2.xboxlive.com			192.168.1.1
dlassets.xboxlive.com			192.168.1.1
dlassets2.xboxlive.com			192.168.1.1

# SRV 调度下载域名，2026-11 新增
5.xb.delivery.microsoft.com		192.168.1.1
assets1.xboxlive.com.edgesuite.net	192.168.1.1
cl-glcb907925.gcdn.co			192.168.1.1
fg.microsoft.map.fastly.net		192.168.1.1

# 以下三组可以不加，不加使用上游 DNS 自动解释，系统只负责跳转国内 CDN
# 可使用下载助手进行测速，筛选出速度最快的 IP。不要使用 IPv6 地址，但允许使用 Akamai 的 IP 地址。

# 第一组（cn1），主下载域名
assets1.xboxlive.cn			xxx.xxx.xxx.xxx
assets2.xboxlive.cn			xxx.xxx.xxx.xxx
d1.xboxlive.cn				xxx.xxx.xxx.xxx
d2.xboxlive.cn				xxx.xxx.xxx.xxx

# 第二组（cn2），XboxOne 部分老游戏下载域名，PC、主机新游戏都不再使用此域名。
dlassets.xboxlive.cn			xxx.xxx.xxx.xxx
dlassets2.xboxlive.cn			xxx.xxx.xxx.xxx

# 第三组（应用下载），商店应用和部分 PC 游戏使用此域名下载
dl.delivery.mp.microsoft.com		xxx.xxx.xxx.xxx
tlu.dl.delivery.mp.microsoft.com	xxx.xxx.xxx.xxx
```

<details>
<summary>如果不想手动逐条添加，可以直接写入配置 /etc/dnsmasq.conf</summary>

```sh
# 编辑配置文件
vi /etc/dnsmasq.conf
```

```text
# 添加以下内容，其余三组 IP 建议在网页管理界面中设置，方便后续更换 IP
address=/assets1.xboxlive.com/192.168.1.1
address=/assets2.xboxlive.com/192.168.1.1
address=/d1.xboxlive.com/192.168.1.1
address=/d2.xboxlive.com/192.168.1.1
address=/xvcf1.xboxlive.com/192.168.1.1
address=/xvcf2.xboxlive.com/192.168.1.1
address=/dlassets.xboxlive.com/192.168.1.1
address=/dlassets2.xboxlive.com/192.168.1.1
address=/5.xb.delivery.microsoft.com/192.168.1.1
address=/assets1.xboxlive.com.edgesuite.net/192.168.1.1
address=/cl-glcb907925.gcdn.co/192.168.1.1
address=/fg.microsoft.map.fastly.net/192.168.1.1
```

```sh
# 保存配置后，重启 dnsmasq 使配置生效
/etc/init.d/dnsmasq restart
```

</details>

![主机名映射](images/OpenWrt/hostnames.png)

**4. 修改 Uhttpd 端口，部分使用了 Nginx 替换 Uhttpd 固件可以省略此步骤。**（修改后进入 OpenWrt 管理页面要用 192.168.1.1:8080，修改端口目的是要让出 80 端口给 Lighttpd 或者 Nginx 使用）
```sh
# uhttpd 监听端口 80 改为 8080，443 改为 8443
# list listen_http '0.0.0.0:80' --> list listen_http '0.0.0.0:8080'
# list listen_http '[::]:80' --> list listen_http '[::]:8080'
# list listen_https '0.0.0.0:443' --> list listen_https '0.0.0.0:8443'
# list listen_https '[::]:443' --> list listen_https '[::]:8443'

vi /etc/config/uhttpd
```
```sh
# 重启 uhttpd
/etc/init.d/uhttpd restart
```
![修改 uhttpd 端口](images/OpenWrt/uhttpd.png)



# 开始安装 http 服务器 （只需要安装其中一个）
<details>
<summary style="font-size: 1.5em; font-weight: bold;">方法一：Lighttpd</summary>

B站视频教程：https://www.bilibili.com/video/BV1wP4y1G7zf

**1.安装 Lighttpd**
<details open>
<summary>OpenWrt 25.12 及更新（apk）</summary>

```sh
apk update
apk add lighttpd lighttpd-mod-redirect lighttpd-mod-proxy
```

</details>

<details>
<summary>OpenWrt 24.10 及更早（opkg）</summary>

```sh
opkg update
opkg install lighttpd lighttpd-mod-redirect lighttpd-mod-proxy
```
</details>

**2.配置 Lighttpd**
```sh
vi /etc/lighttpd/conf.d/1-xbox.conf
```

```sh
# 1. Load the required modules
server.modules += (
    "mod_redirect",
    "mod_proxy"
)

# 2. Redirect core download domains to assets
$HTTP["host"] =~ "^(assets1|d1|xvcf1)\.xboxlive\.com$" {
    url.redirect-code = 302
    url.redirect = ( "(.*)" => "http://assets1.xboxlive.cn$1" )
}

$HTTP["host"] =~ "^(assets2|d2|xvcf2)\.xboxlive\.com$" {
    url.redirect-code = 302
    url.redirect = ( "(.*)" => "http://assets2.xboxlive.cn$1" )
}

# 3. Redirect dlassets domains to their corresponding destinations
$HTTP["host"] == "dlassets.xboxlive.com" {
    url.redirect-code = 302
    url.redirect = ( "(.*)" => "http://dlassets.xboxlive.cn$1" )
}

$HTTP["host"] == "dlassets2.xboxlive.com" {
    url.redirect-code = 302
    url.redirect = ( "(.*)" => "http://dlassets2.xboxlive.cn$1" )
}

# 4. Redirect other Microsoft CDN and SRV-related domains to assets2
$HTTP["host"] =~ "^(5\.xb\.delivery\.microsoft\.com|assets1\.xboxlive\.com\.edgesuite\.net|cl-glcb907925\.gcdn\.co|fg\.microsoft\.map\.fastly\.net)$" {
    url.redirect-code = 302
    url.redirect = ( "(.*)" => "http://assets2.xboxlive.cn$1" )
}

# 5. Fallback proxy: Forward all other requests to the local port 8080
proxy.server = (
    "" => (
        (
            "host" => "127.0.0.1",
            "port" => 8080
        )
    )
)
```

```sh
# 重启 Lighttpd
/etc/init.d/lighttpd restart
```

![lighttpd](images/OpenWrt/lighttpd.png)

</details>


<details>
<summary style="font-size: 1.5em; font-weight: bold;">方法二：Nginx</summary>

**1.安装 Nginx** （固件已内置 Nginx，无需额外安装，并删除 Fallback proxy 后续代码）
<details open>
<summary>OpenWrt 25.12 及更新（apk）</summary>

```sh
apk update
apk add nginx
```

</details>

<details>
<summary>OpenWrt 24.10 及更早（opkg）</summary>

```sh
opkg update
opkg install nginx
```
</details>

**2.配置 Nginx**
```sh
vi /etc/nginx/conf.d/xbox.conf
```

```sh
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

# Fallback proxy: Forward all other requests to the local port 8080
server {
    listen 80 default_server;
    server_name _;

    location / {
        proxy_pass http://127.0.0.1:8080;

        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
```

```sh
# 重启 Nginx
/etc/init.d/nginx restart
```

![nginx](images/OpenWrt/nginx.png)

</details>


<details>
<summary style="font-size: 1.5em; font-weight: bold;">方法三：其它服务器</summary>
Caddy

```sh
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

IIS
https://tieba.baidu.com/p/7151558145

</details>


### 检验效果

分别在终端中执行对应命令，检查 HTTP 状态码和 `Location` 响应头：

```sh
# PowerShell（Windows）
curl.exe -4 -sSI http://assets1.xboxlive.com/ | Select-String -Pattern 'HTTP/|Location:'

# Bash（Linux/macOS）
curl -4 -sSI http://assets1.xboxlive.com/ | grep -iE 'HTTP/|Location:'
```

**预期输出：**

```text
HTTP/1.1 302 Moved Temporarily
Location: http://assets1.xboxlive.cn/
```

如果返回状态码为 `302`，且 `Location` 指向 `http://assets1.xboxlive.cn/` ，则说明重定向配置已生效。


# 相关项目
- **[kamingchan/XboxDownloadOpenWrt](https://github.com/kamingchan/XboxDownloadOpenWrt)**：OpenWrt 路由器 Xbox 下载加速插件
- **[VictorTran1023/openwrt-xbox-fullspeed-kit](https://github.com/VictorTran1023/openwrt-xbox-fullspeed-kit)**：OpenWrt 透明代理环境下的 Xbox 满速下载与分流套件
- **[Zachery-Liu/luci-app-xboxdownload-openwrt](https://github.com/Zachery-Liu/luci-app-xboxdownload-openwrt)**：OpenWrt 的 Xbox 下载加速 LuCI 插件
