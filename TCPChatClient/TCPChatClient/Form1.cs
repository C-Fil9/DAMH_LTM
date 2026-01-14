using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;

namespace TCPChatClient
{
    public partial class Form1 : Form
    {
        private TcpClient client;
        private NetworkStream stream;
        private string lastReceivedFilePath;
        private string clientName;
        private List<string> serverAddresses = new List<string> { "192.168.1.10" }; // Danh sách địa chỉ server
        private int currentServerIndex = 0; // Chỉ số server hiện tại
        private int currentPort = 9999; // Cổng hiện tại

        public Form1()
        {
            InitializeComponent();
        }

        private void btnConnect_Click(object sender, EventArgs e)
        {
            ConnectToServer();
        }

        private void ConnectToServer()
        {
            try
            {
                string ipAddress = serverAddresses[currentServerIndex]; // Lấy địa chỉ server hiện tại
                clientName = txtClientName.Text;

                client = new TcpClient(ipAddress, currentPort);
                stream = client.GetStream();
                UpdateLog("Connected to server as " + clientName + " at " + ipAddress + ":" + currentPort + ".");
                btnConnect.Enabled = false;

                // Gửi tên client đến server
                byte[] nameData = Encoding.UTF8.GetBytes(clientName);
                stream.Write(nameData, 0, nameData.Length);

                // Bắt đầu luồng nhận tin nhắn
                Thread receiveThread = new Thread(ReceiveMessages);
                receiveThread.Start();
            }
            catch (Exception ex)
            {
                UpdateLog("Connection error: " + ex.Message);
                AttemptReconnect(); // Thử kết nối lại
            }
        }

        private void AttemptReconnect()
        {
            currentPort++; // Tăng cổng lên 1
            UpdateLog("Attempting to connect to server at " + serverAddresses[currentServerIndex] + ":" + currentPort);
            ConnectToServer(); // Gọi lại hàm kết nối
        }

        // Nhận tin nhắn
        private void ReceiveMessages()
        {
            byte[] buffer = new byte[1024];
            int bytesRead;

            try
            {
                while (true)
                {
                    // Kiểm tra xem client có còn kết nối không
                    if (client == null || !client.Connected)
                    {
                        UpdateLog("Disconnected from server.");
                        MessageBox.Show("Disconnected from server.", "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        AttemptReconnect(); // Thử kết nối lại
                        break; // Thoát khỏi vòng lặp
                    }

                    // Đọc dữ liệu từ stream
                    bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        UpdateLog("Disconnected from server.");
                        MessageBox.Show("Disconnected from server.", "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        AttemptReconnect(); // Thử kết nối lại
                        break; // Thoát khỏi vòng lặp
                    }

                    string header = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    if (header.StartsWith("TEXT:"))
                    {
                        string message = header.Substring(5);
                        UpdateLog(message);
                    }
                    else if (header.StartsWith("FILE:"))
                    {
                        string[] parts = header.Split(':');
                        string fileName = parts[1];
                        int fileSize = int.Parse(parts[2]);
                        string fileType = parts[3];

                        byte[] fileData = new byte[fileSize];
                        stream.Read(fileData, 0, fileSize);

                        // Lưu file vào thư mục tạm thời
                        string tempPath = Path.Combine(Path.GetTempPath(), fileName);
                        File.WriteAllBytes(tempPath, fileData);
                        lastReceivedFilePath = tempPath; // Lưu đường dẫn file nhận được
                        UpdateLog("File received: " + fileName + ". Click 'Open File' to view.");
                    }
                }
            }
            catch (Exception ex)
            {
                UpdateLog("Error receiving message: " + ex.Message);
                AttemptReconnect(); // Thử kết nối lại khi có lỗi
            }
        }

        private void btnSend_Click(object sender, EventArgs e)
        {
            if (client == null || !client.Connected) return;

            string message = txtMessage.Text;
            if (!string.IsNullOrWhiteSpace(message))
            {
                byte[] data = Encoding.UTF8.GetBytes("TEXT:" + message);
                stream.Write(data, 0, data.Length);
                UpdateLog(clientName + ": " + message);
                txtMessage.Clear();
            }
        }

        private void btnSendFile_Click(object sender, EventArgs e)
        {
            if (client == null || !client.Connected) return;

            OpenFileDialog ofd = new OpenFileDialog();
            if (ofd.ShowDialog() == DialogResult.OK)
            {
                string filePath = ofd.FileName;
                byte[] fileData = File.ReadAllBytes(filePath);
                string fileName = Path.GetFileName(filePath);
                string fileType = Path.GetExtension(fileName).TrimStart('.');

                // Gửi thông tin file
                byte[] fileInfo = Encoding.UTF8.GetBytes("FILE:" + fileName + ":" + fileData.Length + ":" + fileType);
                stream.Write(fileInfo, 0, fileInfo.Length);

                // Gửi dữ liệu file
                stream.Write(fileData, 0, fileData.Length);
                UpdateLog("File sent: " + fileName + " (" + fileType + ")");
            }
        }

        private void btnOpenFile_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(lastReceivedFilePath))
            {
                try
                {
                    System.Diagnostics.Process.Start(lastReceivedFilePath);
                }
                catch (Exception ex)
                {
                    UpdateLog("Error opening file: " + ex.Message);
                }
            }
            else
            {
                UpdateLog("No file to open.");
            }
        }

        private void UpdateLog(string message)
        {
            if (txtLog.InvokeRequired)
            {
                txtLog.Invoke((MethodInvoker)(() => txtLog.AppendText(message + Environment.NewLine)));
            }
            else
            {
                txtLog.AppendText(message + Environment.NewLine);
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            Disconnect();
        }

        private void Disconnect()
        {
            if (client != null && client.Connected)
            {
                try
                {
                    client.Close();
                    UpdateLog("Disconnected from server.");
                }
                catch (Exception ex)
                {
                    UpdateLog("Error disconnecting: " + ex.Message);
                }
            }
        }
    }
}