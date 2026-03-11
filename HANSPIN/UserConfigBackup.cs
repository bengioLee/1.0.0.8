using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HansAuto
{
    public static class UserConfigBackup
    {
        private static readonly string BackupDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "HANS_TAOPIN",
        "HANS_TAOPIN_ConfigBackups"
        );

        // 获取 user.config 文件路径
        public static string GetUserConfigFilePath()
        {
            try
            {
                var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal);
                return config.FilePath;
            }
            catch (Exception)
            {                
                return null;
            }
        }

        // 创建备份
        public static bool BackupUserConfig()
        {
            try
            {
                string sourceFile = GetUserConfigFilePath();
                if (string.IsNullOrEmpty(sourceFile) || !File.Exists(sourceFile))
                {                    
                    return false;
                }

                // 确保备份目录存在
                if (!Directory.Exists(BackupDirectory))
                {
                    Directory.CreateDirectory(BackupDirectory);
                }

                // 生成带时间戳的备份文件名
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string backupFileName = $"user.config.backup_{timestamp}.config";
                string backupPath = Path.Combine(BackupDirectory, backupFileName);

                File.Copy(sourceFile, backupPath, true);               

                // 清理旧的备份文件（保留最近10个）
                CleanupOldBackups();

                return true;
            }
            catch (Exception)
            {                
                return false;
            }
        }

        // 清理旧的备份文件
        private static void CleanupOldBackups(int keepCount = 10)
        {
            try
            {
                var backupFiles = Directory.GetFiles(BackupDirectory, "user.config.backup_*.config")
                                         .Select(f => new FileInfo(f))
                                         .OrderByDescending(f => f.CreationTime)
                                         .ToList();

                for (int i = keepCount; i < backupFiles.Count; i++)
                {
                    backupFiles[i].Delete();                    
                }
            }
            catch (Exception)
            {
               
            }
        }

        // 恢复备份
        public static bool RestoreUserConfig(string backupFilePath = null)
        {
            try
            {
                string targetFile = GetUserConfigFilePath();
                if (string.IsNullOrEmpty(targetFile))
                {
                    //无法确定 user.config 目标路径                   
                    return false;
                }

                // 如果没有指定备份文件，使用最新的备份
                if (string.IsNullOrEmpty(backupFilePath))
                {
                    backupFilePath = GetLatestBackupFile();
                }

                if (string.IsNullOrEmpty(backupFilePath) || !File.Exists(backupFilePath))
                {
                    //备份文件不存在                   
                    return false;
                }

                // 确保目标目录存在
                string targetDir = Path.GetDirectoryName(targetFile);
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                File.Copy(backupFilePath, targetFile, true);
                //user.config 已从备份恢复
                
                return true;
            }
            catch (Exception ex)
            {
                //恢复 user.config 失败                
                return false;
            }
        }

        // 获取最新的备份文件
        public static string GetLatestBackupFile()
        {
            try
            {
                if (!Directory.Exists(BackupDirectory))
                    return null;

                var backupFiles = Directory.GetFiles(BackupDirectory, "user.config.backup_*.config")
                                         .OrderByDescending(f => f)
                                         .FirstOrDefault();

                return backupFiles;
            }
            catch
            {
                return null;
            }
        }

        // 列出所有备份文件
        public static List<string> GetAllBackups()
        {
            try
            {
                if (!Directory.Exists(BackupDirectory))
                    return new List<string>();

                return Directory.GetFiles(BackupDirectory, "user.config.backup_*.config")
                              .OrderByDescending(f => f)
                              .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }    
    }
}
