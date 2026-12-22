using System;

// Low-precision ecliptic series for a decorative sky. UTC and east-positive longitude.
// See https://stjarnhimlen.se/comp/ppcomp.html for coordinate transforms and lunar terms.
class Daylight {
 const double R=Math.PI/180;
 static double Sin(double x){return Math.Sin(x*R);}
 static double Cos(double x){return Math.Cos(x*R);}
 public struct Body {public double X,Altitude;}
 public Body Sun,Moon;
 public double Phase;
 static Body Project(double lon,double lat,double tilt,double sidereal,double observer){
  double x=Cos(lon)*Cos(lat), y=Sin(lon)*Cos(lat)*Cos(tilt)-Sin(lat)*Sin(tilt);
  double z=Sin(lon)*Cos(lat)*Sin(tilt)+Sin(lat)*Cos(tilt);
  double angle=sidereal-Math.Atan2(y,x)/R;
  double up=Sin(observer)*z+Cos(observer)*Math.Sqrt(x*x+y*y)*Cos(angle);
  // Present the east on the left and west on the right even at southern latitudes.
  return new Body{Altitude=Math.Asin(Math.Max(-1,Math.Min(1,up)))/R,X=.5+.421*Sin(angle)};
 }
 public static Daylight At(DateTime utc,double latitude,double longitude){
  double d=(utc-new DateTime(2000,1,1,12,0,0,DateTimeKind.Utc)).TotalDays;
  double tilt=23.4393-.000000356*d,sidereal=280.46061837+360.98564736629*d+longitude;
  double g=357.5291+.98560028*d,l=280.459+.98564736*d;
  double sun=l+1.915*Sin(g)+.020*Sin(2*g);
  double mean=218.31645+13.17639648*d,m=134.9634+13.06499295*d;
  double f=93.2721+13.22935024*d,e=mean-l;
  double moon=mean+6.289*Sin(m)+1.274*Sin(2*e-m)+.658*Sin(2*e)+.214*Sin(2*m)
    -.186*Sin(g)-.114*Sin(2*f)+.059*Sin(2*e-2*m)+.057*Sin(2*e-g-m);
  double beta=5.128*Sin(f)+.280*Sin(m+f)+.277*Sin(m-f)+.173*Sin(2*e-f);
  var result=new Daylight{Sun=Project(sun,0,tilt,sidereal,latitude),Moon=Project(moon,beta,tilt,sidereal,latitude),
   Phase=((moon-sun)%360+360)%360};
  result.Moon.Altitude-=.95*Cos(result.Moon.Altitude);
  return result;
 }
}

// Small local nearest-neighbour regressor. Synthetic reference scenes map measurements
// to visual haze, never to a replacement for the reported weather condition.
class Atmosphere {
 // Visibility (km), relative humidity (%), temperature (C), wind (km/h), haze opacity.
 static readonly double[,] samples={
  {.1,100,4,1,1},{.45,98,9,3,.94},{.9,96,12,5,.83},{1.6,92,8,4,.65},
  {2.8,89,10,6,.48},{4,86,15,7,.32},{6,80,20,10,.17},{10,78,18,7,.05},
  {4,48,31,22,.16},{2,40,34,24,.28},{8,40,26,15,.04},{12,35,33,12,0},
  {10,95,7,4,.12},{6,92,9,3,.28},{15,88,11,4,0},{18,50,22,14,0}
 };
 public static double Haze(double metres,double humidity,double temp,double wind){
  if(metres>=15000)return 0;
  double[] best={double.MaxValue,double.MaxValue,double.MaxValue},value=new double[3];
  for(int i=0;i<samples.GetLength(0);i++){
   double v=(metres/1000-samples[i,0])/2,h=(humidity-samples[i,1])/30;
   double c=(temp-samples[i,2])/24,w=(wind-samples[i,3])/24;
   double distance=v*v+h*h+c*c+w*w;
   for(int k=0;k<3;k++)if(distance<best[k]){
    for(int j=2;j>k;j--){best[j]=best[j-1];value[j]=value[j-1];}
    best[k]=distance;value[k]=samples[i,4];break;
   }
  }
  double total=0,sum=0;
  for(int i=0;i<3;i++){double weight=1/(.01+best[i]);sum+=weight*value[i];total+=weight;}
  return sum/total;
 }
}
