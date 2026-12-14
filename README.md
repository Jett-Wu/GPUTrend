<h1 align="center">
  <img src="assets/gputrend-banner.svg" width="1200" alt="GPU Trend">
</h1>

<p align="center">
  <strong>A portable GPU and server performance monitor for Windows.</strong><br>
  <a href="./GPUTrend.exe?raw=true"><strong>Download GPUTrend.exe</strong></a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#简体中文">简体中文</a>
</p>

Watch your PC and multiple Linux servers from one window. The sidebar shows the busiest GPU on each active host. Pick a card to compare compute activity with VRAM use, then follow its processes down to the user and launch command.

<p align="center">
  <a href="assets/gputrend-overview.webp"><picture>
    <source media="(max-width: 600px)" srcset="assets/gputrend-overview-compact.webp"/>
    <img src="assets/gputrend-overview.webp" width="1100" alt="GPU Trend in dark mode with two A100 GPUs, system resources and usage by user">
  </picture></a><br>
  <sub>Sample data · GPU 0 is computing 76% of the time and using 57% of its memory.</sub>
</p>

### From a spike to a process

- **Compare hosts.** Switch with <kbd>Ctrl</kbd> + <kbd>Tab</kbd>. Each active host keeps the last 60 seconds in memory. Hover over a chart to compare all metrics at the same instant.
- **Trace usage.** Click the compute process count to filter by GPU, or select a user to see their jobs. Press <kbd>Ctrl</kbd> + <kbd>F</kbd> to search the current table.

<p align="center">
  <a href="assets/gputrend-processes.webp"><picture>
    <source media="(max-width: 600px)" srcset="assets/gputrend-processes-compact.webp"/>
    <img src="assets/gputrend-processes.webp" width="834" alt="The vision account runs train.py with 32 GiB of VRAM on GPU 0 and a CPU-only preparation job">
  </picture></a>
</p>

**Keep an eye on a run.** Press <kbd>Ctrl</kbd> + <kbd>M</kbd> to pin a compact view above your editor. Press <kbd>Esc</kbd> to return. Minimizing the app pauses sampling.

<p align="center"><img src="assets/gputrend-compact.webp" width="398" alt="Compact GPU Trend window showing GPU and VRAM history, CPU, RAM and network throughput"></p>

## Quick start

Double-click `GPUTrend.exe` on **Windows 10 (1903+) or Windows 11** with **.NET Framework 4.8+**. The client supports nine interface languages and light, dark or system themes.

| Monitor | First connection |
| --- | --- |
| This PC | Choose **Monitor this Windows PC**. |
| Linux server | Drop a TXT or JSON profile list onto the welcome screen, or choose **Add manually** and enter the collector address. Existing Strata profiles still work. |

The **access token** is the passcode set by the person running the collector. Remembered tokens are encrypted for your Windows account. **Export profiles** shares the list without tokens.

<details>
<summary>Set up a Linux collector</summary>

1. Copy [labmon.py](./labmon.py?raw=true) to the server. Run `python3 labmon.py --ask-token` and choose a monitoring passcode.
2. In Windows PowerShell, replace `user@server` with your SSH login and run `ssh -N -L 8787:127.0.0.1:8787 user@server`.
3. Keep both commands running. Add `http://127.0.0.1:8787` in GPU Trend and enter your monitoring passcode.

</details>

**Technology** · C# and WPF on Windows, Windows system APIs and NVIDIA NVML for local metrics. The Linux collector uses Python 3.7+, `/proc` and `nvidia-smi`. GPU monitoring requires NVIDIA hardware. Per-process metrics depend on driver support and permissions.

---

## 简体中文

**GPU Trend 是一款轻量、便携的服务器 GPU 性能监视器。** 在 Windows 上打开一个 EXE，就能同时查看本机和多台 Linux 服务器。侧栏显示各台机器上最忙的显卡，点进主机可以对照 GPU 利用率与显存占比，再查到具体用户和实验进程。

[**下载 GPUTrend.exe**](./GPUTrend.exe?raw=true) · [快速开始](#快速开始) · [English](#from-a-spike-to-a-process)

<p align="center">
  <a href="assets/gputrend-overview-zh.webp"><picture>
    <source media="(max-width: 600px)" srcset="assets/gputrend-overview-compact-zh.webp"/>
    <img src="assets/gputrend-overview-zh.webp" width="1100" alt="深色模式下的两张 A100 显卡、系统资源和用户占用">
  </picture></a><br>
  <sub>示例数据 · GPU 0 在采样期间有 76% 的时间执行计算，显存占用了 57%。</sub>
</p>

### 从曲线查到实验进程

- **对比主机**　按 <kbd>Ctrl</kbd> + <kbd>Tab</kbd> 切换服务器，已连接的主机继续采样，最近 60 秒的曲线只保留在内存中。鼠标悬停在曲线上，就能对照同一时刻的各项读数。
- **查找进程**　点「计算进程」下的数字，只看当前显卡上的进程。也可以点用户名查看该用户的实验，按 <kbd>Ctrl</kbd> + <kbd>F</kbd> 搜索当前表格。

<p align="center">
  <a href="assets/gputrend-processes-zh.webp"><picture>
    <source media="(max-width: 600px)" srcset="assets/gputrend-processes-compact-zh.webp"/>
    <img src="assets/gputrend-processes-zh.webp" width="834" alt="vision 用户的 train.py 在 GPU 0 上占用了 32 GiB 显存，展开后可复制启动命令">
  </picture></a>
</p>

**边写代码边看实验**　按 <kbd>Ctrl</kbd> + <kbd>M</kbd> 打开置顶小窗，按 <kbd>Esc</kbd> 回到原来的位置。最小化窗口会暂停采样。

<p align="center"><img src="assets/gputrend-compact-zh.webp" width="398" alt="置顶小窗中的显卡曲线、CPU、内存和网络吞吐量"></p>

### 快速开始

在装有 **.NET Framework 4.8 或更高版本** 的 **Windows 10（1903 及以上）或 Windows 11** 上双击 `GPUTrend.exe`。界面支持简繁中文等 9 种语言选项，主题可选浅色、深色或跟随系统。

| 监控对象 | 首次连接 |
| --- | --- |
| 本机 | 点「监控这台 Windows 电脑」。 |
| Linux 服务器 | 把 TXT 或 JSON 配置列表拖入欢迎页，或点「手动添加」填写采集端地址。原有的 Strata 配置可直接沿用。 |

**访问令牌**是部署采集端的人设置的监控口令。勾选「在此电脑免密登录」后，口令由当前 Windows 账户加密保存。「导出配置」只分享服务器列表，不包含口令。

<details>
<summary>首次部署 Linux 采集端</summary>

1. 把 [labmon.py](./labmon.py?raw=true) 复制到服务器，运行 `python3 labmon.py --ask-token`，按提示设置监控口令。
2. 在 Windows PowerShell 中把 `user@server` 换成自己的 SSH 登录信息，运行 `ssh -N -L 8787:127.0.0.1:8787 user@server`。
3. 保持采集端和隧道运行。在 GPU Trend 中添加 `http://127.0.0.1:8787`，输入刚设置的监控口令。

</details>

**技术栈**　Windows 客户端采用 C# 和 WPF，通过 Windows 系统 API 与 NVIDIA NVML 读取本机指标。Linux 采集端采用 Python 3.7+、`/proc` 和 `nvidia-smi`。GPU 监控支持 NVIDIA 显卡，逐进程指标取决于驱动支持和用户权限。
