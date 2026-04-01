namespace LocalStack.src.Services.SQS
{
    using Microsoft.ML.OnnxRuntime;
    using Microsoft.ML.OnnxRuntime.Tensors;
    using SixLabors.ImageSharp;
    using SixLabors.ImageSharp.Processing;
    using SixLabors.ImageSharp.PixelFormats;

    public class CatClassifier
    {
        private readonly InferenceSession _yoloSession;

        private const int YoloSize = 640;
        private const int CatClassId = 15;
        private const float CatConfidenceThreshold = 0.5f;

        public record ClassificationResult(bool IsCat, string Label, float Confidence);

        public CatClassifier(IWebHostEnvironment env)
        {
            var modelsPath = Path.Combine(env.ContentRootPath, "src/Models");
            _yoloSession = new InferenceSession(Path.Combine(modelsPath, "yolov8n.onnx"));
        }

        public async Task<ClassificationResult> ClassifyAsync(Stream imageStream)
        {
            using var image = await Image.LoadAsync<Rgb24>(imageStream);
            image.Mutate(x => x.Resize(YoloSize, YoloSize));

            var tensor = ImageToTensor(image, YoloSize);

            var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("images", tensor)
        };

            using var results = _yoloSession.Run(inputs);
            var output = results.First().AsEnumerable<float>().ToArray();

            // YOLOv8 output: [1, 84, 8400]
            // 84 = 4 coords (x,y,w,h) + 80 clases COCO
            // 8400 = número de detecciones candidatas
            var numDetections = 8400;

            float bestCatConfidence = 0f;

            for (int i = 0; i < numDetections; i++)
            {
                var catScore = output[i + (CatClassId + 4) * numDetections];
                if (catScore > bestCatConfidence)
                    bestCatConfidence = catScore;
            }

            var isCat = bestCatConfidence > CatConfidenceThreshold;
            return new ClassificationResult(isCat, isCat ? "cat" : "no cat", bestCatConfidence);
        }

        private static DenseTensor<float> ImageToTensor(Image<Rgb24> image, int size)
        {
            var tensor = new DenseTensor<float>([1, 3, size, size]);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var pixel = image[x, y];
                    tensor[0, 0, y, x] = pixel.R / 255f;
                    tensor[0, 1, y, x] = pixel.G / 255f;
                    tensor[0, 2, y, x] = pixel.B / 255f;
                }
            }

            return tensor;
        }
    }
}
