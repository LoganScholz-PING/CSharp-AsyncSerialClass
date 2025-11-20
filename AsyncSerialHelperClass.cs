using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace helloOvercomingWindowsSerialDeficiencies
{
    class AsyncSerialHelperClass : IDisposable
    {
        /* ================= EXAMPLE USAGE =================
         
        public partial class MainWindow : Window
        {
            private AsyncSerialHelperClass? serialHelperClass;

            public MainWindow()
            {
                InitializeComponent();

                serialHelperClass = new AsyncSerialHelperClass("COM20", 115200, 0x3C, 0x3E);
                serialHelperClass.FrameReceived += OnFrameReceived;
                serialHelperClass.Start();

                TestWrite();
            }

            public async void TestWrite()
            {
                await Task.Delay(5000);
                await serialHelperClass.WriteAsync("?\n");
            }

            public void OnFrameReceived(byte[] frame)
            {
                string text = Encoding.ASCII.GetString(frame);

                this.Dispatcher.Invoke(
                () =>
                {
                    // you can pass data and interact with your UI thread using this Dispatcher.Invoke
                    lbListBoxOutput.Items.Insert(0, text);
                });
            }

            private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
            {
                serialHelperClass?.Dispose();
            }

        }

        ====================================================== */

        public readonly SerialPort serialPort; // public so you can call .IsOpen on it
        private readonly byte startByte;
        private readonly byte endByte;
        private Task? readingTask;
        private bool disposed;

        public event Action<byte[]>? FrameReceived;

        public AsyncSerialHelperClass(string portName, int baudRate, byte startByte, byte endByte)
        {
            this.startByte = startByte;
            this.endByte = endByte;

            serialPort = new SerialPort(portName, baudRate)
            {
                Encoding = Encoding.ASCII,
                ReadTimeout = -1,
                WriteTimeout = 1000,
                DtrEnable = true,
                RtsEnable = true
            };

            serialPort.Open();
        }

        public void Start()
        {
            if (readingTask != null)
            {
                throw new InvalidOperationException("Already started");
            }
                
            readingTask = Task.Run(ReadLoopAsync);
        }

        private async Task ReadLoopAsync()
        {
            var buffer = new byte[1];
            var frameBuffer = new List<byte>();
            bool inFrame = false;

            while (serialPort.IsOpen && !disposed)
            {
                int bytesRead = await serialPort.BaseStream.ReadAsync(buffer, 0, 1);

                if (bytesRead > 0)
                {
                    byte b = buffer[0];

                    if (b == startByte)
                    {
                        frameBuffer.Clear();
                        inFrame = true;
                    }
                    else if (b == endByte && inFrame)
                    {
                        FrameReceived?.Invoke(frameBuffer.ToArray());
                        frameBuffer.Clear();
                        inFrame = false;
                    }
                    else if (inFrame)
                    {
                        frameBuffer.Add(b);
                    }
                }
            }
        }

        /// <summary>
        /// Converts incoming string to ASCII byte array and then writes to Serial BaseStream asynchronously 
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        /// <exception cref="ObjectDisposedException"></exception>
        /// <exception cref="InvalidOperationException"></exception>
        public async Task WriteAsync(string message)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AsyncSerialHelperClass));
            }

            if (!serialPort.IsOpen)
            {
                throw new InvalidOperationException("Serial port is not open.");
            }

            var data = new List<byte>();
            data.AddRange(Encoding.ASCII.GetBytes(message));

            // Write asynchronously to BaseStream
            await serialPort.BaseStream.WriteAsync(data.ToArray(), 0, data.Count);
            await serialPort.BaseStream.FlushAsync();
        }

        /// <summary>
        /// Appends a newline character (ASCII 0x0D AKA \r) to the end of the data packet and then writes to Serial BaseStream asynchronously 
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        /// <exception cref="ObjectDisposedException"></exception>
        /// <exception cref="InvalidOperationException"></exception>
        public async Task WriteLineAsync(string message)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AsyncSerialHelperClass));
            }

            if (!serialPort.IsOpen)
            {
                throw new InvalidOperationException("Serial port is not open.");
            }

            char[] trimChars = { '\r', '\n' };
            message = message.Trim(trimChars);
            message = $"{message}\r";

            var data = new List<byte>();
            data.AddRange(Encoding.ASCII.GetBytes(message));

            // Write asynchronously to BaseStream
            await serialPort.BaseStream.WriteAsync(data.ToArray(), 0, data.Count);
            await serialPort.BaseStream.FlushAsync();
        }

        public void Dispose()
        {
            disposed = true;
            serialPort.Dispose();
        }

    }
}
