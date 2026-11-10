"""Real-media integration tests. Synthetic fixtures never approve a user project."""
import copy
import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
import uuid

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import reference_director as rd
import workflow_engine as engine


class DirectorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp=tempfile.TemporaryDirectory(prefix='ravix-director-')
        cls.root=Path(cls.temp.name)
        from PIL import Image, ImageDraw
        for i,c in enumerate(('#fff4e5','#e5f4ff','#f4e5ff')):
            im=Image.new('RGB',(320,180),c); draw=ImageDraw.Draw(im)
            draw.ellipse((100,30,220,150),fill=('#ff6633','#3388ff','#9933ff')[i]); im.save(cls.root/f'{i}.png')
        cls.audio=cls.root/'voice.wav'
        rd.run(['ffmpeg','-v','error','-y','-f','lavfi','-i','sine=frequency=440:duration=3','-c:a','pcm_s16le',str(cls.audio)])
        cls.ref=cls.root/'reference.mp4'
        rd.run(['ffmpeg','-v','error','-y','-loop','1','-i',str(cls.root/'0.png'),'-i',str(cls.audio),'-t','3','-vf','fps=30','-c:v','libx264','-pix_fmt','yuv420p','-c:a','aac',str(cls.ref)])

    @classmethod
    def tearDownClass(cls): cls.temp.cleanup()

    def state(self):
        return {'id':uuid.uuid4().hex,'name':'Synthetic test','mode':'ai_video','stage':'assets','status':'ready',
                'inputs':{'audio':str(self.audio),'audio_hash':rd.sha(self.audio),'script':'one two three','clips':[]},
                'fps':30,'size':[320,180],'duration':3,'words':[{'word':w,'start':i,'end':i+1} for i,w in enumerate(['one','two','three'])],
                'materials':[{'role':'style_reference','path':str(self.ref),'sha256':rd.sha(self.ref)}],
                'scenes':[{'id':str(i+1),'text':w,'visual':'Synthetic circle','start_frame':i*30,'end_frame':(i+1)*30} for i,w in enumerate(['one','two','three'])]}

    def call(self,s,action,**data): return rd.handle('director_'+action,s,data,self.root)

    def ready(self):
        s=self.state();self.call(s,'configure',mode='same_edit',sample_seconds=2,max_repairs_per_shot=1)
        self.call(s,'analyze',max_frames=4)
        self.call(s,'observe',observations=[{'reference_id':'r1','start':0,'end':3,'category':'composition','basis':'frames','description':'Synthetic circle centred on a pale background','confidence':1}])
        self.call(s,'plan')
        recipe=copy.deepcopy(s['director']['recipe'])
        for i,shot in enumerate(recipe['shots']):
            shot.update(renderer='local',asset={'path':str(self.root/f'{i}.png')},zoom=[1,1.05],
                        text_layers=[{'text':'सूर्य की ऊर्जा','start':0,'end':1,'x':.5,'y':.8,'size':24,'color':'#ffffff','font':'Nirmala UI','animation':'fade'}])
        self.call(s,'recipe',recipe=recipe)
        return s

    def review(self,s):
        r=s['director']['render'];self.call(s,'compare')
        self.call(s,'review',render_id=r['id'],audio_checked=True,findings='Synthetic integration fixture approval only; no user media.',
                  shots=[{'scene_id':x['scene_id'],'passed':True,'findings':'Synthetic test contract approval'} for x in r['shots']])

    def test_render_review_repair_cache_and_pack(self):
        s=self.ready()
        with self.assertRaisesRegex(ValueError,'sample'): self.call(s,'render',scope='full')
        self.call(s,'render',scope='sample'); self.assertEqual(len(s['director']['render']['shots']),2)
        with self.assertRaisesRegex(ValueError,'Compare'): self.call(s,'review',render_id='wrong')
        self.review(s);self.call(s,'render',scope='full')
        self.assertEqual(s['director']['render']['reused_shots'],2)
        self.assertEqual(s['director']['render']['rendered_shots'],1)
        self.review(s); self.assertEqual(s['stage'],'render')
        previous_data=engine.DATA; engine.DATA=self.root
        try:
            engine.render(s)
            self.assertEqual(s['stage'],'review')
            s['stage']='complete';s['review_output_hash']=rd.sha(s['output'])
            s['project']={'output_folder':str(self.root/'deliverables')}
            engine.materials.export_package(s)
            self.assertTrue((Path(s['delivery']['folder'])/'Reference-Director'/'Recipe.json').is_file())
            self.assertTrue((Path(s['delivery']['folder'])/'Premiere.xml').is_file())
        finally: engine.DATA=previous_data
        self.call(s,'save_pack',name='Synthetic pale style')
        pack=json.loads(next((self.root/'DirectorPacks').glob('*.json')).read_text())
        self.assertNotIn(str(self.root),json.dumps(pack));self.assertNotIn('सूर्य',json.dumps(pack,ensure_ascii=False))
        export=self.root/'delivery';export.mkdir(exist_ok=True);rd.export_sources(s,export)
        self.assertTrue((export/'Reference-Director'/'Recipe.json').exists())
        self.call(s,'repair',scene_ids=['2'],patches=[{'scene_id':'2','changes':{'zoom':[1,1.1]}}])
        self.call(s,'render',scope='sample')
        self.assertEqual(s['director']['render']['reused_shots'],1)
        self.assertEqual(s['director']['render']['rendered_shots'],1)
        with self.assertRaisesRegex(ValueError,'retry limit'): self.call(s,'repair',scene_ids=['2'])

    def test_contract_guards(self):
        s=self.state();self.call(s,'configure')
        with self.assertRaisesRegex(ValueError,'Analyze references first'): self.call(s,'plan')
        with self.assertRaises(ValueError): self.call(s,'configure',sample_seconds=float('nan'))
        with self.assertRaisesRegex(ValueError,'budget'): self.call(s,'job_receipt',provider='test',job_id='x',reserved_cost=1)
        with self.assertRaisesRegex(ValueError,'acknowledgement'): self.call(s,'job_receipt',provider='test',job_id='x')
        self.call(s,'job_receipt',provider='test',job_id='x',unknown_cost_approved=True)
        with self.assertRaisesRegex(ValueError,'already recorded'): self.call(s,'job_receipt',provider='test',job_id='x',unknown_cost_approved=True)

    def test_reference_change_and_recipe_invalidation(self):
        s=self.ready()
        changed=copy.deepcopy(s)
        changed['materials'].append({'role':'style_reference','path':str(self.root/'1.png'),'sha256':rd.sha(self.root/'1.png')})
        with self.assertRaisesRegex(ValueError,'attachments changed'):
            self.call(changed,'recipe',recipe=changed['director']['recipe'])
        s['director_assets_installed']='previous-approved-render'
        s['stage']='complete';s['output']='old.mp4';s['delivery']={'folder':'old'}
        s['style_review']={'style_approved':True}
        self.call(s,'recipe',recipe=s['director']['recipe'])
        self.assertEqual(s['stage'],'assets')
        self.assertNotIn('output',s);self.assertNotIn('delivery',s);self.assertNotIn('style_review',s)
        with self.assertRaisesRegex(ValueError,'Invalid project ID'):
            self.call({'id':'../../outside'},'configure')

    def test_still_reference_cannot_claim_motion(self):
        s=self.state();s['materials']=[{'role':'style_reference','path':str(self.root/'0.png'),'sha256':rd.sha(self.root/'0.png')}]
        self.call(s,'configure');self.call(s,'analyze')
        with self.assertRaisesRegex(ValueError,'still image'):
            self.call(s,'observe',observations=[{'reference_id':'r1','start':0,'end':0,'category':'motion','basis':'frames','description':'Unsupported inferred camera movement'}])

    def test_workflow_receipts_and_guide(self):
        original=(engine.DATA,engine.STYLE_LIBRARY,engine.LESSONS_FILE)
        engine.DATA=self.root/'workflow';engine.STYLE_LIBRARY=engine.DATA/'StyleLibrary';engine.LESSONS_FILE=engine.DATA/'lessons.json'
        try:
            s=self.state();db=engine.connect();db.execute('insert into runs(id,state) values(?,?)',(s['id'],json.dumps(s)));db.commit();db.close()
            req={'action':'director_configure','run_id':s['id'],'request_id':uuid.uuid4().hex,'data':{'mode':'same_look'}}
            a=engine.dispatch(req);b=engine.dispatch(req);self.assertEqual(a,b)
            self.assertIn('director_render',engine.dispatch({'action':'director_guide'})['actions'])
            self.assertTrue(engine.dispatch({'action':'next','run_id':s['id']})['reference_director'])
            s['project']={'storage':'link'}
            db=engine.connect();db.execute('update runs set state=? where id=?',(json.dumps(s),s['id']));db.commit();db.close()
            fork=engine.dispatch({'action':'director_fork','run_id':s['id'],'request_id':uuid.uuid4().hex,'data':{'mode':'same_edit'}})
            self.assertNotEqual(fork['id'],s['id'])
            self.assertEqual(fork['words'],s['words'])
            self.assertEqual(fork['records']['director_source_project'],s['id'])
            self.assertEqual(engine.dispatch({'action':'status','run_id':s['id']})['name'],s['name'])
            req['data']['mode']='same_edit'
            with self.assertRaisesRegex(ValueError,'reused'): engine.dispatch(req)
        finally: engine.DATA,engine.STYLE_LIBRARY,engine.LESSONS_FILE=original


if __name__=='__main__': unittest.main(verbosity=2)
