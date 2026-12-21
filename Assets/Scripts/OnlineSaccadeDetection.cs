using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using System.Collections;

// * Code convered to C# from C.
// * Original may be found at https://github.com/richardschweitzer/OnlineSaccadeDetection/blob/master/python/detect_saccade_pure_C_ONSET.c
// * NthSmallestElement()/quick_select() refactored to be extended from T[]

/** Velocity-based online saccade detection, by Richard Schweitzer.
 * Inspired by the approach of Engbert & Mergenthaler (2006).
 * Input:
 * - x, y gaze positions and corresponding timestamps (must be sorted!) in milliseconds
 * - threshold factor: is multiplied with the median-based standard deviation of velocity samples
 * - above thresholds needed: how many samples that pass the test criteria do we need to accept a saccade?
 * - restrict direction min and max: We can limit the direction of detected saccades to certain directions specified by two values.
 *   For example, 250 and 290 limit the detection to saccades that go upwards (given that 0/0 is in the upper left).
 *   If you don't want to use the direction criterion, set both values to zero. 
 * - sampling_freq: specify a sampling rate in Hz to resample to.
 * - anchor_vel_thres: for detection of actual saccade onset, how many SDs are the lower limit?
 * - print_results: If 0, then results are not printed and interpolation vectors are not returned
 *
 * Output:
 * - sac_detected: was saccade detected, i.e., 0 or 1
 * - sac_t, sac_vx, sac_vy: time and velocity when detection happened
 * - threshold_vx, threshold_vy: velocity thresholds applied (sd * threshold factor)
 * - sac_t_onset: actual saccade onset.
 *
 * Remarks: This version applied additional smoothing to the first and last velocity samples.
**/
public enum OSDResultsType
{
    Invalid, NegativeDetection, PositiveDetection
}
public struct OSDResults
{
    // sac_detected = double.NaN means blink/invalid. =0 means no saccade, =1 means saccade detected.
    public OSDResultsType resultsType;
    public double sac_t, sac_vx, sac_vy; // results of saccade detection
    public double threshold_vx, threshold_vy; // velocity threshold criteria
    public double saccadeOnsetTime; // actual saccade onset
}

[System.Serializable]
public struct OSDParameters
{
    public int numSamplesForThresholdCal, numSamplesToCheckForSaccade, resampleFrequency;
    public float peakVelocityMinThresholdFactor, anchorMinVelocityThresholdFactor;

    public static OSDParameters OSDPaperDefault => new OSDParameters()
    {
        numSamplesForThresholdCal = 15,
        numSamplesToCheckForSaccade = 3,
        resampleFrequency = 0,
        peakVelocityMinThresholdFactor = 10,
        anchorMinVelocityThresholdFactor = 10,
    };
}
public class OnlineSaccadeDetection
{
    private int numSamplesForThresholdCal, numSamplesToCheckForSaccade, resampleFrequency;
    private double peakVelocityMinThresholdFactor, anchorMinVelocityThresholdFactor;

    private List<double> xHistory, yHistory, tHistory;
    private int currentNSamples = 0;

    public OnlineSaccadeDetection() : this(OSDParameters.OSDPaperDefault) { }

    public OnlineSaccadeDetection(OSDParameters parameters)
    {
        xHistory = new List<double>();
        yHistory = new List<double>();
        tHistory = new List<double>();

        UpdateParams(parameters);
    }

    public void ResetData()
    {
        xHistory.Clear();
        yHistory.Clear();
        tHistory.Clear();
        currentNSamples = 0;
    }

    public void AddData(double x, double y, double t)
    {
        this.xHistory.Add(x);
        this.yHistory.Add(y);
        this.tHistory.Add(t);
        this.currentNSamples++;
    }
    public void AddData(List<double> x, List<double> y, List<double> t)
    {
        this.xHistory.AddRange(x);
        this.yHistory.AddRange(y);
        this.tHistory.AddRange(t);
        this.currentNSamples += t.Count;
    }

    public (List<double>, List<double>, List<double>) GetData()
    {
        return (xHistory, yHistory, tHistory);
    }

    public void UpdateParams(OSDParameters parameters)
    {
        UpdateParams(
            parameters.numSamplesForThresholdCal,
            parameters.peakVelocityMinThresholdFactor,
            parameters.numSamplesToCheckForSaccade,
            parameters.resampleFrequency,
            parameters.anchorMinVelocityThresholdFactor
            );
    }

    public void UpdateParams(int? numSamplesforThresholdCal = null, double? peakVelocityMinThresholdFactor = null, int? numSamplesToCheckForSaccade = null, int? resampleFrequency = null, double? anchorMinVelocityThresholdFactor = null)
    {
        if (numSamplesforThresholdCal != null) this.numSamplesForThresholdCal = (int)numSamplesforThresholdCal;
        if (peakVelocityMinThresholdFactor != null) this.peakVelocityMinThresholdFactor = (double)peakVelocityMinThresholdFactor;
        if (numSamplesToCheckForSaccade != null) this.numSamplesToCheckForSaccade = (int)numSamplesToCheckForSaccade;
        if (resampleFrequency != null) this.resampleFrequency = (int)resampleFrequency;
        if (anchorMinVelocityThresholdFactor != null) this.anchorMinVelocityThresholdFactor = (double)anchorMinVelocityThresholdFactor;
    }

    public OSDResults RunDetection()
    {
        int _ind = Math.Max(0, currentNSamples - numSamplesForThresholdCal);
        return RunDetection(xHistory.Skip(_ind).ToArray(), yHistory.Skip(_ind).ToArray(), tHistory.Skip(_ind).ToArray());
        //return RunDetection(xHistory.ToArray(), yHistory.ToArray(), tHistory.ToArray());
    }

    public OSDResults RunDetection(double[] x, double[] y, double[] t)
    {
        return RunDetection(
            x: x,
            y: y,
            t: t,
            thres_fac: peakVelocityMinThresholdFactor,
            above_thres_needed: numSamplesToCheckForSaccade,
            restrict_dir_min: 0,
            restrict_dir_max: 0,
            sampling_freq: resampleFrequency,
            anchor_vel_thres: anchorMinVelocityThresholdFactor,
            is_print_results: false,
            n_elements: (int)t.Length
        );
    }

    double vec_to_degree(double x_here, double y_here)
    {
        double deg_here;
        deg_here = Math.Atan2(y_here, x_here) * 180 * 1.0 / Math.PI;
        if (deg_here < 0)
        {
            deg_here = deg_here + 360;
        }
        // printf("x_here=%g y_here=%g deg_here=%g \n", x_here, y_here, deg_here);
        return deg_here;
    }

    /* FIND ADJACENT VALUES IN VECTOR FUNCTION */
    int find_adjacent_values(double val, int start_here, int end_here, double[] vector)
    {
        for (int i = start_here; i < end_here - 1; i++)
        {
            if (val >= vector[i] && val < vector[i + 1]) return i;
        }
        return -1;
    }



    private OSDResults RunDetection(double[] x, double[] y, double[] t,
                   double thres_fac, int above_thres_needed,
                   int restrict_dir_min, int restrict_dir_max,
                   int sampling_freq, double anchor_vel_thres, bool is_print_results,
                   int n_elements
                  )
    {
        OSDResults results_struct = new OSDResults();
        if (currentNSamples < numSamplesForThresholdCal) return results_struct;

        // output
        OSDResultsType _osdResultsType = OSDResultsType.NegativeDetection;
        double sac_t, sac_vx, sac_vy; // results of saccade detection
        double threshold_vx, threshold_vy; // velocity threshold criteria
        double sac_t_onset; // actual saccade onset

        // others
        int ncols_x, ncols_y, ncols_t, ncols_inter, ncols_v, ncols_v_sq;     // size of vectors
        int it; // the iterator for our loops
        int do_run_detection; // is set to zero, if any error should occur


        // get dimensions of the input vectors and check that they all have the same length
        ncols_x = n_elements;
        ncols_y = n_elements;
        ncols_t = n_elements;

        // print some intro
        if (is_print_results)
        {
            //fprintf(stdout, "\n\n\nRunning Velocity-based Sac Detection by Richard Schweitzer with following parameters:\n");
            //fprintf(stdout, "thres_fac=%i above_thres_needed=%i restrict_dir_min=%i restrict_dir_max=%i sampling_freq=%i anchor_vel_thres=%i print_results=%i n_samples=%i\n",
            //        thres_fac, above_thres_needed, restrict_dir_min, restrict_dir_max, sampling_freq, anchor_vel_thres, print_results, ncols_x);
        }

        // make sure that we have a long enough input vector
        if (ncols_t < (2 * above_thres_needed))
        {
            do_run_detection = 0;
            //fprintf(stdout, "ERROR: You must supply a vector of a length that is at least twice of the number of samples needed above threshold!");
        }
        else
        {
            do_run_detection = 1; // ALL GOOD!
        }

        // transform the input vectors, in case they're nonuniformly sampled
        double time_passed = t[ncols_t - 1] - t[0];
        double fd_uniform = time_passed / (double)ncols_t; // frame duration in milliseconds

        ncols_inter = ncols_t + 1; // length for the interpolated samples
        if (sampling_freq > 0)
        { // we interpolate based on the given sampling rate
            fd_uniform = 1000 / (double)sampling_freq; // frame duration in milliseconds
            ncols_inter = (int)Math.Round(time_passed / fd_uniform) + 1; // length of the interpolated samples
        }
        if (is_print_results)
        {
            //fprintf(stdout, "Last t = %g, total time = %g\n", t[ncols_t - 1], time_passed);
            //fprintf(stdout, "Last x = %g, last y = %g\n", x[ncols_x - 1], y[ncols_y - 1]);
            //fprintf(stdout, "Number of samples = %i\n", ncols_t);
        }

        // run through time and interpolate X and Y for all uniform timestamps
        double cum_t = t[0];
        int kt = 0;
        double[] t_inter = new double[ncols_inter], x_inter = new double[ncols_inter], y_inter = new double[ncols_inter];

        for (it = 0; it < ncols_inter - 1; it++)
        {
            // make a uniform time series
            t_inter[it] = cum_t;
            cum_t += fd_uniform;
            // find adjacent values for interpolation
            kt = find_adjacent_values(t_inter[it], kt, ncols_t, t);
            //        if (print_results[0] != 0) {
            //            //fprintf(stdout, "it = %i, t_inter[it] = %g, t[kt] = %g, t[kt+1] = %g\n", it, t_inter[it], t[kt], t[kt+1]);
            //        }
            // linear interpolation here for X
            x_inter[it] = ((x[kt + 1] - x[kt]) * (1.0 / (t[kt + 1] - t[kt]))) * (t_inter[it] - t[kt]) + x[kt];
            // linear interpolation here for Y
            y_inter[it] = ((y[kt + 1] - y[kt]) * (1.0 / (t[kt + 1] - t[kt]))) * (t_inter[it] - t[kt]) + y[kt];
        }
        // the last interpolated sample is always the raw sample
        t_inter[ncols_inter - 1] = t[ncols_t - 1];
        x_inter[ncols_inter - 1] = x[ncols_x - 1];
        y_inter[ncols_inter - 1] = y[ncols_y - 1];
        // write out interpolated values, if needed and make interpolation results available to matlab
        if (is_print_results)
        {
            for (it = 0; it < ncols_inter; it++)
            {
                if (it == 0)
                {
                    //fprintf(stdout, "it, t_inter, x_inter, y_inter\n");
                }
                //fprintf(stdout, "%i, %g, %g, %g\n", it, t_inter[it], x_inter[it], y_inter[it]);
            }
        }

        // compute the velocity from uniformly sampled data
        ncols_v = ncols_inter - 1;
        double[] vx_temp = new double[ncols_v], vy_temp = new double[ncols_v], vt = new double[ncols_v]; // temporary arrays for velocity
        for (it = 0; it < ncols_v; it++)
        { // compute velocity here
            vx_temp[it] = (x_inter[it + 1] - x_inter[it]) * (1.0 / (t_inter[it + 1] - t_inter[it]));
            vy_temp[it] = (y_inter[it + 1] - y_inter[it]) * (1.0 / (t_inter[it + 1] - t_inter[it]));
            vt[it] = t_inter[it + 1];
        }

        // since data is now uniformly sampled, use a 5-point moving window here, just like Engbert & Mergenthaler
        double[] vx = new double[ncols_v], vy = new double[ncols_v]; // arrays for velocity (smooth)
        for (it = 0; it < ncols_v; it++)
        {
            if (it == ncols_v - 1)
            { // last value
                vy[it] = (vy_temp[it - 1] + vy_temp[it] + vy_temp[it]) * (1.0 / 3.0);
                vx[it] = (vx_temp[it - 1] + vx_temp[it] + vx_temp[it]) * (1.0 / 3.0);
            }
            else if (it == 0)
            { // first value
                vy[it] = (vy_temp[it] + vy_temp[it] + vy_temp[it + 1]) * (1.0 / 3.0);
                vx[it] = (vx_temp[it] + vx_temp[it] + vx_temp[it + 1]) * (1.0 / 3.0);
            }
            else if (it == ncols_v - 2)
            { // second last value
                vy[it] = (vy_temp[it - 2] + vy_temp[it - 1] + vy_temp[it] + vy_temp[it + 1] + vy_temp[it + 1]) * (0.2);
                vx[it] = (vx_temp[it - 2] + vx_temp[it - 1] + vx_temp[it] + vx_temp[it + 1] + vx_temp[it + 1]) * (0.2);
            }
            else if (it == 1)
            { // second value
                vy[it] = (vy_temp[it - 1] + vy_temp[it - 1] + vy_temp[it] + vy_temp[it + 1] + vy_temp[it + 2]) * (0.2);
                vx[it] = (vx_temp[it - 1] + vx_temp[it - 1] + vx_temp[it] + vx_temp[it + 1] + vx_temp[it + 2]) * (0.2);
            }
            else
            { // all others
                vy[it] = (vy_temp[it - 2] + vy_temp[it - 1] + vy_temp[it] + vy_temp[it + 1] + vy_temp[it + 2]) * (0.2);
                vx[it] = (vx_temp[it - 2] + vx_temp[it - 1] + vx_temp[it] + vx_temp[it + 1] + vx_temp[it + 2]) * (0.2);
            }
        }

        // compute the median velocity and standard deviation for each x and y
        double median_vx, median_vy, sd_vx, sd_vy; // values to compute the thresholds
        if (do_run_detection == 1)
        {
            ncols_v_sq = ncols_v - above_thres_needed; // number of elements without the ones that will be tested
            double[] vx_sq = new double[ncols_v_sq], vy_sq = new double[ncols_v_sq]; // median-cleaned and squared vectors
            median_vx = vx.NthSmallestElement<double>(ncols_v_sq);
            median_vy = vy.NthSmallestElement<double>(ncols_v_sq);
            for (it = 0; it < ncols_v_sq; it++)
            {
                vx_sq[it] = Math.Pow(vx[it] - median_vx, 2);
                vy_sq[it] = Math.Pow(vy[it] - median_vy, 2);
            }
            sd_vx = Math.Sqrt(vx_sq.NthSmallestElement<double>(ncols_v_sq));
            sd_vy = Math.Sqrt(vy_sq.NthSmallestElement<double>(ncols_v_sq));
            if (is_print_results)
            {
                //fprintf(stdout, "Median: x=%g y=%g\n", median_vx, median_vy);
                //fprintf(stdout, "SD: x=%g y=%g\n", sd_vx, sd_vy);
            }
        }
        else
        { // we cannot compute thresholds, because we don't have enough samples!
            median_vx = double.NaN;
            median_vy = double.NaN;
            sd_vx = double.NaN;
            sd_vy = double.NaN;
        }

        // compute the thresholds
        threshold_vx = sd_vx * (double)thres_fac;
        threshold_vy = sd_vy * (double)thres_fac;
        if (is_print_results)
        {
            //fprintf(stdout, "Threshold: x=%g y=%g\n", threshold_vx, threshold_vy);
        }

        // compute the test criteria for the last few samples
        short test_criterion, direction_criterion;
        int above_thresholds = 0;
        int detected_at = 0; // position at which we have the needed number of samples
        double deg;
        if (do_run_detection == 0 ||
                Double.IsNaN(threshold_vx) || Double.IsNaN(threshold_vy) ||
                threshold_vx == 0 || threshold_vy == 0)
        {
            // one of the thresholds is NaN, meaning we have recorded a blink
            _osdResultsType = OSDResultsType.Invalid;
            sac_t = double.NaN;
            sac_vx = double.NaN;
            sac_vy = double.NaN;
            sac_t_onset = double.NaN;
            //        if (print_results != 0) {
            //fprintf(stdout, "->STOP. There are NaNs or zeros in computed thresholds!\n");
            //        }
        }
        else
        {
            // let's try to detect a saccade in the last n samples specified by above_thres_needed
            for (it = ncols_v - above_thres_needed; it < ncols_v; it++)
            {
                if (is_print_results)
                {
                    //fprintf(stdout, "->TEST sample %i with ncols_v=%i\n", it + 1, ncols_v);
                }
                // compute the Engbert & Mergenthaler test criterion
                //double _tmp = Math.Pow(vx[it] * (1.0 / threshold_vx), 2) + Math.Pow(vy[it] * (1.0 / threshold_vy), 2);
                //if (_tmp != 0) Debug.Log(vx[it] + " | " + vy[it] + " | " + _tmp + " >> " + (_tmp > 1));

                if ((Math.Pow(vx[it] * (1.0 / threshold_vx), 2) + Math.Pow(vy[it] * (1.0 / threshold_vy), 2)) > 1)
                {
                    test_criterion = 1;
                }
                else
                {
                    test_criterion = 0;
                }
                if (is_print_results)
                {
                    //fprintf(stdout, "vx=%g vy=%g\n", vx[it], vy[it]);
                    //fprintf(stdout, "test_criterion=%i\n", test_criterion);
                }
                // compute the new direction criterion, if specified
                if (test_criterion == 1)
                {
                    if (restrict_dir_min == 0 || restrict_dir_max == 0)
                    {
                        direction_criterion = 1;
                    }
                    else
                    {
                        deg = vec_to_degree(vx[it], vy[it]);
                        if (is_print_results)
                        {
                            //fprintf(stdout, "deg=%g\n", deg);
                        }
                        // is direction still in our acceptable range?
                        if (restrict_dir_max > restrict_dir_min)
                        { // any saccade
                            if (deg < (double)restrict_dir_max &&
                                    deg > (double)restrict_dir_min)
                            {
                                direction_criterion = 1;
                            }
                            else
                            {
                                direction_criterion = 0;
                            }
                        }
                        else
                        { // rightward saccade
                            if ((deg >= 0.0 && deg < (double)restrict_dir_max) ||
                                    (deg <= 360.0 && deg > (double)restrict_dir_min))
                            {
                                direction_criterion = 1;
                            }
                            else
                            {
                                direction_criterion = 0;
                            }
                        }
                    }
                    if (is_print_results)
                    {
                        //fprintf(stdout, "direction_criterion=%i\n", direction_criterion);
                    }
                    // has this sample succeeded at both criteria?
                    if (direction_criterion == 1)
                    {
                        above_thresholds += 1;
                    }
                    if (above_thresholds == above_thres_needed)
                    {
                        detected_at = it;
                    }
                    if (is_print_results)
                    {
                        //fprintf(stdout, "above_thresholds=%i\n", above_thresholds);
                    }
                }
            }
            // did all samples succeed the test criteria? If so, it's a saccade!
            if (detected_at > 0)
            {
                if (is_print_results)
                {
                    //fprintf(stdout, "SACCADE DETECTED!\n");
                }
                _osdResultsType = OSDResultsType.PositiveDetection;
                sac_t = vt[detected_at];
                sac_vx = vx[detected_at];
                sac_vy = vy[detected_at];
            }
            else
            {
                if (is_print_results)
                {
                    //fprintf(stdout, "NO SACCADE DETECTED.\n");
                }
                _osdResultsType = 0;
                sac_t = Double.NaN;
                sac_vx = Double.NaN;
                sac_vy = Double.NaN;
            }

            // NEW: here we walk back in time to find the actual onset of the saccade.
            // i.e., we consider the beginning of the saccade as the first sample that
            // falls below the specified velocity threshold (formerly lambda=5).
            double anchor_thres_vx = sd_vx * (double)anchor_vel_thres;
            double anchor_thres_vy = sd_vy * (double)anchor_vel_thres;
            sac_t_onset = Double.NaN;
            if (_osdResultsType == OSDResultsType.PositiveDetection)
            {
                if (is_print_results)
                {
                    //fprintf(stdout, "Now checking for actual saccade onset with:\n");
                    //fprintf(stdout, "anchor_thres_vx=%g anchor_thres_vy=%g\n", anchor_thres_vx, anchor_thres_vy);
                }
                it = detected_at; // start searching backwards from detection point
                // as long as we haven't decided about the real saccade onset and
                // we still have samples to look at:
                while (Double.IsNaN(sac_t_onset) && it > 0)
                {
                    // we decide for the onset of the saccade when we are below the regular E&M threshold
                    if (is_print_results)
                    {
                        //fprintf(stdout, "it=%i vx=%g vy=%g\n", it, vx[it], vy[it]);
                    }
                    if ((Math.Pow(vx[it] * (1.0 / anchor_thres_vx), 2) + Math.Pow(vy[it] * (1.0 / anchor_thres_vy), 2)) < 1
                            )
                    {
                        sac_t_onset = vt[it]; // we have found a sample below threshold
                        if (is_print_results)
                        {
                            //fprintf(stdout, "Actual saccade onset detected.\n");
                        }
                    }
                    else
                    {
                        it -= 1; // next sample backwards
                    }
                }
            }
        } // end of saccade detection

        // RETURN THE RESULTS STRUCT:
        /* struct detection_results {
            double sac_detected, sac_t, sac_vx, sac_vy; // results of saccade detection
            double threshold_vx, threshold_vy; // velocity threshold criteria
            double sac_t_onset; // actual saccade onset }; */
        results_struct.resultsType = _osdResultsType;
        results_struct.sac_t = sac_t;
        results_struct.sac_vx = sac_vx;
        results_struct.sac_vy = sac_vy;
        results_struct.threshold_vx = threshold_vx;
        results_struct.threshold_vy = threshold_vy;
        results_struct.saccadeOnsetTime = sac_t_onset;
        return results_struct;
    }

}
