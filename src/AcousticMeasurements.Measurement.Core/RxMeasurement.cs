using System.Collections.Generic;

namespace AcousticMeasurements.Measurement
{
    /// <summary>
    /// RVS / TVR analizi — RX'in NEREDEN geldiğinden bağımsız: sayısal sensör, kendi DAQ sürücünüz, osiloskop…
    /// Gereken tek şey kesintisiz RX örnekleri (volt) + örnekleme hızı (<see cref="RxCapture"/>); TX ile ortak saat gerekmez.
    /// <see cref="DigitalRxMeasurement"/> ile birebir aynıdır (o ad sayısal sensör için konmuştu; bu genel addır).
    /// </summary>
    public static class RxMeasurement
    {
        /// <inheritdoc cref="DigitalRxMeasurement.Analyze"/>
        public static DigitalMeasurementResult Analyze(MeasurementSetup setup, RxCapture capture, LocatorOptions? options = null) =>
            DigitalRxMeasurement.Analyze(setup, capture, options);

        /// <inheritdoc cref="DigitalRxMeasurement.Check"/>
        public static List<string> Check(MeasurementSetup setup, RxCapture capture) =>
            DigitalRxMeasurement.Check(setup, capture);
    }
}
