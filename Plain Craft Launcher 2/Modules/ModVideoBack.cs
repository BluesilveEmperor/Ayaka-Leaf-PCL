namespace PCL;

public static class ModVideoBack
{
    public static bool isMinimized = false; // 窗口是否被最小化

    /// <summary>
    ///     尝试开始视频背景播放
    /// </summary>
    public static void VideoPlay()
    {
        ModBase.RunInUi(() =>
        {
            if (ModMain.frmMain.VideoBack.Source is not null && !isMinimized)
            {
                try
                {
                    ModMain.frmMain.VideoBack.Play();
                    ModBase.Log("[UI] 已开始视频背景播放");
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, "[UI] 开始视频背景播放失败");
                }
            }
        });
    }

    /// <summary>
    ///     尝试停止视频背景播放
    /// </summary>
    public static void VideoStop()
    {
        ModBase.RunInUi(() =>
        {
            try
            {
                ModMain.frmMain.VideoBack.Source = null;
                ModMain.frmMain.VideoBack.Stop();
                ModMain.frmMain.VideoBack.Position = TimeSpan.Zero;
                ModBase.Log("[UI] 已停止视频背景播放");
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[UI] 停止视频背景播放失败");
            }
        });
    }

    /// <summary>
    ///     尝试暂停视频背景播放
    /// </summary>
    public static void VideoPause()
    {
        ModBase.RunInUi(() =>
        {
            if (ModMain.frmMain.VideoBack.Source is null) return;
            try
            {
                ModMain.frmMain.VideoBack.Pause();
                ModBase.Log("[UI] 已暂停视频背景播放");
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[UI] 暂停视频背景播放失败");
            }
        });
    }
}
