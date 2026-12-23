# OpenWrt 实现 Xbox 游戏下载自动重定向至国内 CDN
提速原理请参考 PC [Xbox下载助手](https://github.com/skydevil88/XboxDownload "Xbox下载助手")。
支持 Docker 路由器(小米、TP-LINK 等部分型号)、NAS 也可以通过 Docker 使用 macvlan 创建独立 ip 安装 Nginx 实现跳转国内下载。


# 一、前期准备
**1.1 Xbox 使用此方法时，需要关闭路由器的 IPv6 功能，以防 Xbox 优先使用外部 IPv6 DNS，绕过本地 IPv4 DNS 设置。**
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

**1.2 禁止 Xbox 使用 DNS SRV 获取备用 CDN 绕过规则。**(可选，后面有兜底跳转国内 CDN)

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


**1.3 添加下载域名映射。**

在 LuCI 中进入「网络 → DNS → DNS 记录 → 主机名映射」。
```
# 需要跳转国内 CDN 下载域名。
# 请将 192.168.1.1 替换为您的 OpenWrt 路由器的实际 IP 地址。
assets1.xboxlive.com			192.168.1.1
assets2.xboxlive.com			192.168.1.1
d1.xboxlive.com				192.168.1.1
d2.xboxlive.com				192.168.1.1
xvcf1.xboxlive.com			192.168.1.1
xvcf2.xboxlive.com			192.168.1.1
dlassets.xboxlive.com			192.168.1.1
dlassets2.xboxlive.com			192.168.1.1

# SRV 调度下载域名，2026-11 新增。
5.xb.delivery.microsoft.com		192.168.1.1
assets1.xboxlive.com.edgesuite.net	192.168.1.1
cl-glcb907925.gcdn.co			192.168.1.1
fg.microsoft.map.fastly.net		192.168.1.1

# 以下三组可以不加，不加使用上游 DNS 自动解释，系统只负责跳转国内 CDN 下载。
# 可使用下载助手进行测速，筛选出速度最快的 IP。不要使用 IPv6 地址，但允许使用 Akamai 的 IP 地址。

# 第一组（cn1）：主要游戏下载域名组，各域名可分别配置不同的 IP（可选）。当首个域名对应的 IP 失效时，Xbox 会自动尝试下一个域名。
assets1.xboxlive.cn                  xxx.xxx.xxx.xxx
assets2.xboxlive.cn                  xxx.xxx.xxx.xxx
d1.xboxlive.cn                       xxx.xxx.xxx.xxx
d2.xboxlive.cn                       xxx.xxx.xxx.xxx

# 第二组（cn2）：Xbox One 部分老游戏使用的下载域名组，目前的 PC 和主机游戏已不再使用此组域名，各域名可分别配置不同的 IP（可选）。
dlassets.xboxlive.cn                 xxx.xxx.xxx.xxx
dlassets2.xboxlive.cn                xxx.xxx.xxx.xxx

# 第三组（应用下载）：用于下载商店应用和部分 PC 游戏，组内域名无需分别配置不同的 IP。
dl.delivery.mp.microsoft.com        xxx.xxx.xxx.xxx
tlu.dl.delivery.mp.microsoft.com    xxx.xxx.xxx.xxx
```

<details>
<summary>如果不想手动逐条添加，可以直接写入配置 /etc/dnsmasq.conf</summary>

```sh
# 编辑配置文件
vi /etc/dnsmasq.conf
```

添加以下内容，其余三组域名建议通过 LuCI 网页管理界面进行设置，方便后续修改或更换 IP 地址。
```text
# Please replace 192.168.1.1 with the actual IP address of your OpenWrt router.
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


# 二、修改 Web 服务器配置
<details>
<summary style="font-size: 1.5em; font-weight: bold;">2.1 uHTTPd 配置（OpenWrt 默认 Web 服务器）</summary>

```sh
# 创建目录
mkdir -p /etc/uhttpd

# 创建重定向规则
cat > /etc/uhttpd/xbox-redirect.json <<'EOF'
{
  "request": [
    [
      "case",
      "HTTP_HOST",
      {
        "assets1.xboxlive.com": [
          "redirect",
          "http://assets1.xboxlive.cn%REQUEST_URI%"
        ],
        "assets2.xboxlive.com": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ],
        "d1.xboxlive.com": [
          "redirect",
          "http://d1.xboxlive.cn%REQUEST_URI%"
        ],
        "d2.xboxlive.com": [
          "redirect",
          "http://d2.xboxlive.cn%REQUEST_URI%"
        ],
        "xvcf1.xboxlive.com": [
          "redirect",
          "http://assets1.xboxlive.cn%REQUEST_URI%"
        ],
        "xvcf2.xboxlive.com": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ],
        "dlassets.xboxlive.com": [
          "redirect",
          "http://dlassets.xboxlive.cn%REQUEST_URI%"
        ],
        "dlassets2.xboxlive.com": [
          "redirect",
          "http://dlassets2.xboxlive.cn%REQUEST_URI%"
        ],
        "5.xb.delivery.microsoft.com": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ],
        "assets1.xboxlive.com.edgesuite.net": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ],
        "cl-glcb907925.gcdn.co": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ],
        "fg.microsoft.map.fastly.net": [
          "redirect",
          "http://assets2.xboxlive.cn%REQUEST_URI%"
        ]
      }
    ]
  ]
}
EOF

# 配置规则文件
uci set uhttpd.main.json_script='/etc/uhttpd/xbox-redirect.json'
uci commit uhttpd

# 重启 uHTTPd
/etc/init.d/uhttpd restart
```

</details>


<details>
<summary style="font-size: 1.5em; font-weight: bold;">2.2 Nginx 配置（适用于使用 Nginx 替代 uHTTPd 的固件）</summary>

```sh
# 创建重定向规则
cat > /etc/nginx/conf.d/xbox-redirect.conf <<'EOF'
server_names_hash_bucket_size 64;

server {
    listen 80;
    server_name
        assets1.xboxlive.com
        xvcf1.xboxlive.com;

    return 302 http://assets1.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        assets2.xboxlive.com
        xvcf2.xboxlive.com;

    return 302 http://assets2.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        d1.xboxlive.com;

    return 302 http://d1.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        d2.xboxlive.com;

    return 302 http://d2.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        dlassets.xboxlive.com;

    return 302 http://dlassets.xboxlive.cn$request_uri;
}

server {
    listen 80;
    server_name
        dlassets2.xboxlive.com;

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
EOF

# 重启 Nginx
/etc/init.d/nginx restart
```

</details>

# 三、检验效果

分别在终端中执行对应命令：

<details>
<summary>PowerShell（Windows）</summary>

```powershell
$hosts = @(
  "assets1.xboxlive.com"
  "assets2.xboxlive.com"
  "d1.xboxlive.com"
  "d2.xboxlive.com"
  "xvcf1.xboxlive.com"
  "xvcf2.xboxlive.com"
  "dlassets.xboxlive.com"
  "dlassets2.xboxlive.com"
  "5.xb.delivery.microsoft.com"
  "assets1.xboxlive.com.edgesuite.net"
  "cl-glcb907925.gcdn.co"
  "fg.microsoft.map.fastly.net"
)

foreach ($hostName in $hosts) {
  $result = & curl.exe -4 -sS -o NUL `
    -w "%{remote_ip} %{http_code} %{redirect_url}" `
    "http://${hostName}/" 2>&1

  "{0,-45} {1}" -f $hostName, ($result -join "")
}

```
</details>

<details>
<summary>Bash（Linux/macOS）</summary>

```sh
for host in \
  assets1.xboxlive.com \
  assets2.xboxlive.com \
  d1.xboxlive.com \
  d2.xboxlive.com \
  xvcf1.xboxlive.com \
  xvcf2.xboxlive.com \
  dlassets.xboxlive.com \
  dlassets2.xboxlive.com \
  5.xb.delivery.microsoft.com \
  assets1.xboxlive.com.edgesuite.net \
  cl-glcb907925.gcdn.co \
  fg.microsoft.map.fastly.net
do
  printf '%-45s ' "$host"
  curl -4 -sS -o /dev/null \
    -w '%{remote_ip} %{http_code} %{redirect_url}\n' \
    "http://${host}/"
done
```
</details>


**预期输出：**

```text
assets1.xboxlive.com                          192.168.1.1 302 http://assets1.xboxlive.cn/
assets2.xboxlive.com                          192.168.1.1 302 http://assets2.xboxlive.cn/
d1.xboxlive.com                               192.168.1.1 302 http://d1.xboxlive.cn/
d2.xboxlive.com                               192.168.1.1 302 http://d2.xboxlive.cn/
xvcf1.xboxlive.com                            192.168.1.1 302 http://assets1.xboxlive.cn/
xvcf2.xboxlive.com                            192.168.1.1 302 http://assets2.xboxlive.cn/
dlassets.xboxlive.com                         192.168.1.1 302 http://dlassets.xboxlive.cn/
dlassets2.xboxlive.com                        192.168.1.1 302 http://dlassets2.xboxlive.cn/
5.xb.delivery.microsoft.com                   192.168.1.1 302 http://assets2.xboxlive.cn/
assets1.xboxlive.com.edgesuite.net            192.168.1.1 302 http://assets2.xboxlive.cn/
cl-glcb907925.gcdn.co                         192.168.1.1 302 http://assets2.xboxlive.cn/
fg.microsoft.map.fastly.net                   192.168.1.1 302 http://assets2.xboxlive.cn/
```

如果返回的服务器 IP 为 `192.168.1.1`、HTTP 状态码为 `302`，且重定向目标地址（`Location`）指向预期的国内 CDN 域名（如 `http://assets1.xboxlive.cn/`），则说明请求已到达本地重定向服务，且重定向配置已生效。

其中，服务器 IP 表示实际建立 HTTP 连接的对端地址；`302` 表示服务器要求客户端临时重定向；`Location` 表示重定向的目标地址。


# 相关项目
- **[kamingchan/XboxDownloadOpenWrt](https://github.com/kamingchan/XboxDownloadOpenWrt)**：OpenWrt 路由器 Xbox 下载加速插件
- **[VictorTran1023/openwrt-xbox-fullspeed-kit](https://github.com/VictorTran1023/openwrt-xbox-fullspeed-kit)**：OpenWrt 透明代理环境下的 Xbox 满速下载与分流套件
- **[Zachery-Liu/luci-app-xboxdownload-openwrt](https://github.com/Zachery-Liu/luci-app-xboxdownload-openwrt)**：OpenWrt 的 Xbox 下载加速 LuCI 插件
